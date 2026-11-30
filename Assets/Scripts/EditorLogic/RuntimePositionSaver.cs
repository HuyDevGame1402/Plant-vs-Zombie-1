using UnityEngine;
using System;
using System.Collections.Generic;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement; // THÊM DÒNG NÀY
#endif

[ExecuteAlways]
public class RuntimePositionSaver : MonoBehaviour
{
#if UNITY_EDITOR

    [SerializeField, HideInInspector]
    private string instanceId;

    private string SaveKey => "RuntimePositionSaver_" + instanceId;

    [Serializable]
    private class PositionData
    {
        public string[] objectIds;
        public Vector3[] positions;
    }

    private void OnEnable()
    {
        if (string.IsNullOrEmpty(instanceId))
        {
            instanceId = Guid.NewGuid().ToString();
            EditorUtility.SetDirty(this);
        }

        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    }

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        // Trước khi vào Play Mode: lưu ID các con trực tiếp
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            CacheChildren();
        }

        // Khi sắp thoát Play Mode: lưu vị trí hiện tại
        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            CapturePositions();
        }

        // Sau khi Unity trở về Edit Mode: khôi phục vị trí mới
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            string key = SaveKey;

            EditorApplication.delayCall += () =>
            {
                ApplyPositions(key);
            };
        }
    }

    private void CacheChildren()
    {
        PositionData data = new PositionData();

        int count = transform.childCount;

        data.objectIds = new string[count];
        data.positions = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            Transform child = transform.GetChild(i);

            GlobalObjectId id =
                GlobalObjectId.GetGlobalObjectIdSlow(child);

            data.objectIds[i] = id.ToString();
            data.positions[i] = child.localPosition;
        }

        SessionState.SetString(
            SaveKey,
            JsonUtility.ToJson(data)
        );
    }

    private void CapturePositions()
    {
        string json = SessionState.GetString(SaveKey, "");

        if (string.IsNullOrEmpty(json))
            return;

        PositionData data = JsonUtility.FromJson<PositionData>(json);

        if (data == null || data.objectIds == null)
            return;

        int count = Mathf.Min(
            transform.childCount,
            data.objectIds.Length
        );

        for (int i = 0; i < count; i++)
        {
            // Lấy vị trí mới nhất trong Play Mode
            data.positions[i] = transform.GetChild(i).localPosition;
        }

        SessionState.SetString(
            SaveKey,
            JsonUtility.ToJson(data)
        );
    }

    private static void ApplyPositions(string key)
    {
        string json = SessionState.GetString(key, "");

        if (string.IsNullOrEmpty(json))
            return;

        PositionData data = JsonUtility.FromJson<PositionData>(json);

        if (data == null || data.objectIds == null ||
            data.positions == null)
            return;

        int count = Mathf.Min(
            data.objectIds.Length,
            data.positions.Length
        );

        HashSet<Scene> dirtyScenes = new HashSet<Scene>();

        for (int i = 0; i < count; i++)
        {
            if (string.IsNullOrEmpty(data.objectIds[i]))
                continue;

            GlobalObjectId id;

            if (!GlobalObjectId.TryParse(data.objectIds[i], out id))
                continue;

            Transform target =
                GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id)
                as Transform;

            if (target == null)
                continue;

            Undo.RecordObject(target, "Save Runtime Position");

            target.localPosition = data.positions[i];

            PrefabUtility.RecordPrefabInstancePropertyModifications(target);

            EditorUtility.SetDirty(target);

            if (target.gameObject.scene.IsValid())
            {
                dirtyScenes.Add(target.gameObject.scene);
            }
        }

        foreach (Scene scene in dirtyScenes)
        {
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // Xóa dữ liệu tạm sau khi áp dụng
        SessionState.EraseString(key);

        Debug.Log("[RuntimePositionSaver] Đã lưu vị trí các GameObject con trực tiếp!");
    }

#endif
}
