// =====================================================================
//  CrazyDaveReanim.cs  (v4)  -  1 file duy nhat
//  Chay Crazy Dave (PvZ reanim) tren UI Canvas, giong cach SunReanimUI:
//  moi bo phan = 1 Image con + Sprite cat tu atlas (Sprite.Create).
//  Rotation + skew (kx, ky) duoc xu ly chinh xac bang 2 cap RectTransform.
//
//  v3: - Sua dau goc kx, ky (mat / rau / cang tay het lech)
//      - Them PlayAnimation(name, loop, onCompleted)
//  v4: - Them atlas bo sung (Wall-nut)
//      - Them PlayIdleHandingWallnut() va PlayTalkHandingWallnut()
//
//  CACH DUNG:
//   1. Keo script vao 1 GameObject nam TRONG Canvas.
//   2. Keo 3 file vao 3 o: Atlas Texture (PNG), Atlas Json, Reanim Json.
//   3. Keo them Extra Atlas Texture + Extra Atlas Json (co anh Wall-nut).
//   4. Bam Play.   Phim 1..9, 0, Q, W, E = chay tung animation.
//
//  LUU Y: ten file phai la CrazyDaveReanim.cs
// =====================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CrazyDaveReanim : MonoBehaviour
{
    [Header("=== Keo 3 file vao day ===")]
    public Texture2D atlasTexture;
    public TextAsset atlasJson;
    public TextAsset reanimJson;

    [Header("=== Atlas bo sung (Wall-nut) ===")]
    public Texture2D extraAtlasTexture;
    public TextAsset extraAtlasJson;

    [Header("=== Chinh cu Wall-nut ===")]
    public string wallnutImageId = "IMAGE_REANIM_WALLNUT_BODY";
    [Tooltip("Lech so voi goc tren-trai cua Dave_handinghand. x duong = sang phai, y duong = XUONG")]
    public Vector2 wallnutOffset = new Vector2(70f, -8f);
    public float wallnutScale = 0.8f;
    public float wallnutRotation = 0f;
    [Tooltip("Cu nut nam ngay SAU bo phan nay (bo phan nay se che len cu nut)")]
    public string wallnutBehindPart = "Dave_handinghand2";

    [Header("=== Hien thi ===")]
    [Tooltip("Ti le phong to (reanim goc cao ~700px)")]
    public float scale = 0.35f;
    [Tooltip("Toa do x,y trong reanim tinh theo do phan giai goc, anh atlas 960 to gap doi -> nhan 2")]
    public float positionScale = 2f;
    [Tooltip("Diem (da nhan positionScale) se nam o tam GameObject")]
    public Vector2 pivotOffset = new Vector2(0f, 300f);
    public bool flipX = false;

    [Header("=== Animation ===")]
    public string startAnimation = "anim_idle";
    public bool loop = true;
    public float speed = 1f;
    public bool playEnterFirst = true;
    public bool previewAll = false;
    public bool useUnscaledTime = true;

    [Header("=== Test ===")]
    public bool enableKeyboard = true;
    public bool keyLoop = true;
    public bool showDebugButtons = true;

    public event Action<string> onAnimationFinished;

    /// true khi da nap xong atlas + reanim (sau Awake), luc nay moi goi PlayAnimation duoc
    public bool IsReady { get { return loaded; } }

    // ----------------------------------------------------------------
    struct Frame { public float x, y, kx, ky, sx, sy; public bool visible; public int img; }

    class Part
    {
        public string name;
        public Frame[] frames;
        public RectTransform node;    // vi tri + rotation phi + scale (S1,S2)
        public RectTransform imgRt;   // rotation theta + kich thuoc anh
        public Image image;
        public int curImg = -1;
    }

    class Clip { public string name; public int start, end; }

    const string IdleHanding = "anim_idle_handing";
    const string TalkHanding = "anim_talk_handing";

    readonly List<Part> parts = new List<Part>();
    readonly List<Clip> clips = new List<Clip>();
    readonly List<Sprite> sprites = new List<Sprite>();
    readonly List<Vector2> pixelSizes = new List<Vector2>();
    readonly List<Rect> atlasRects = new List<Rect>();   // pixel, toa do tren-trai
    float atlasW, atlasH;

    RectTransform root;
    float fps = 24f;
    Clip clip;
    int clipIndex;
    float pos;
    bool clipLoop;
    string nextClip;
    bool nextLoop;
    Action onComplete;
    bool loaded;
    bool loggedQuads;

    Sprite nutSprite;
    Image nutImage;
    bool nutOn;      // true = dang chay 1 trong 2 animation cam Wall-nut

    // ================================================================
    void Awake()
    {
        if (GetComponentInParent<Canvas>() == null)
            Debug.LogWarning("[CrazyDaveReanim] GameObject nay phai nam TRONG mot Canvas!");

        if (atlasTexture == null || atlasJson == null || reanimJson == null)
        {
            Debug.LogError("[CrazyDaveReanim] Chua keo du 3 file.");
            return;
        }

        try
        {
            LoadAtlas();
            BuildSprites();
            LoadReanim();
            BuildHierarchy();
        }
        catch (Exception e)
        {
            Debug.LogError("[CrazyDaveReanim] Loi: " + e);
            return;
        }

        // loi atlas bo sung khong lam hong cac animation goc
        try { BuildWallnut(); }
        catch (Exception e) { Debug.LogError("[CrazyDaveReanim] Loi atlas Wall-nut: " + e); }

        loaded = true;
    }

    void Start()
    {
        Debug.Log("[CrazyDave] START CALLED - clip = " +
        (clip != null ? clip.name : "NULL"));
        if (!loaded) return;
        if (clip != null) return;   // da co code goi Play/PlayAnimation truoc Start thi khong de len
        Debug.Log("[CrazyDaveReanim] v4 parts=" + parts.Count + " clips=" + clips.Count +
                  " sprites=" + sprites.Count + " tex=" + atlasTexture.width + "x" + atlasTexture.height);

        if (playEnterFirst && FindClip("anim_enter") != null && startAnimation != "anim_enter")
            Play("anim_enter", false, startAnimation, loop);
        else
            Play(startAnimation, loop);
    }

    void OnDestroy()
    {
        foreach (var s in sprites) if (s != null) Destroy(s);
        if (nutSprite != null) Destroy(nutSprite);
    }

    // ================================================================
    //  PUBLIC API
    // ================================================================
    public void Play(string clipName, bool looping = true) { Play(clipName, looping, null, true); }

    public void Play(string clipName, bool looping, string thenClip, bool thenLoop)
    {
        Debug.Log("[CrazyDave] PLAY: " + clipName);
        var c = FindClip(clipName);
        if (c == null) { Debug.LogWarning("[CrazyDaveReanim] Khong co clip: " + clipName); return; }
        clip = c;
        clipIndex = clips.IndexOf(c);
        clipLoop = looping;
        nextClip = thenClip;
        nextLoop = thenLoop;
        onComplete = null;          // huy callback cu khi chuyen animation
        nutOn = false;              // animation goc khong cam nut
        pos = 0f;
        Apply();
    }

    /// Chay animation theo ten, loop hoac khong, goi onCompleted khi chay xong.
    /// loop = false: onCompleted goi 1 lan khi het animation.
    /// loop = true : onCompleted goi moi khi hoan thanh 1 vong lap.
    public bool PlayAnimation(
    string name,
    bool loop = false,
    Action onCompleted = null,
    bool holdWallnut = false)
    {
        if (FindClip(name) == null)
        {
            Debug.LogWarning("[CrazyDaveReanim] Khong co clip: " + name);
            return false;
        }

        // Nếu yêu cầu cầm Wall-nut
        if (holdWallnut)
        {
            if (!CanHoldWallnut(name))
                return false;
        }

        Play(name, loop, null, true);

        nutOn = holdWallnut;
        Apply();

        onComplete = onCompleted;

        return true;
    }

    /// Idle handing + cam Wall-nut (lap lien tuc)
    public bool PlayIdleHandingWallnut()
    {
        if (!CanHoldWallnut(IdleHanding)) return false;
        Play(IdleHanding, true, null, true);
        nutOn = true;
        Apply();
        return true;
    }

    /// Talk handing + cam Wall-nut.
    /// loop = false: noi 1 lan roi tu ve idle handing (van cam nut), sau do goi onCompleted.
    /// loop = true : noi lien tuc, onCompleted goi sau moi vong.
    public bool PlayTalkHandingWallnut(bool loop = false, Action onCompleted = null)
    {
        if (!CanHoldWallnut(TalkHanding)) return false;
        Play(TalkHanding, loop, loop ? null : IdleHanding, true);
        onComplete = onCompleted;
        nutOn = true;
        Apply();
        return true;
    }

    public IList<string> ClipNames()
    {
        var l = new List<string>();
        foreach (var c in clips) l.Add(c.name);
        return l;
    }

    bool CanHoldWallnut(string clipName)
    {
        if (!loaded) return false;
        if (nutImage == null)
        {
            Debug.LogError("[CrazyDaveReanim] Chua co anh Wall-nut. Kiem tra Extra Atlas Texture / Json.");
            return false;
        }
        return FindClip(clipName) != null;
    }

    // ================================================================
    //  UPDATE
    // ================================================================
    void Update()
    {
        if (!loaded) return;
        if (enableKeyboard) HandleKeys();
        if (clip == null) return;

        pos += (useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime) * fps * speed;
        int len = Mathf.Max(1, clip.end - clip.start);

        if (pos >= len)
        {
            if (previewAll)
            {
                onAnimationFinished?.Invoke(clip.name);
                clipIndex = (clipIndex + 1) % clips.Count;
                clip = clips[clipIndex];
                clipLoop = false;
                nutOn = false;
                pos = 0f;
            }
            else if (clipLoop)
            {
                pos -= len * Mathf.Floor(pos / len);
                onComplete?.Invoke();                       // moi vong lap
            }
            else
            {
                pos = len - 0.0001f;
                string finished = clip.name;
                string n = nextClip;
                bool nl = nextLoop;
                var cb = onComplete;
                nextClip = null;
                onComplete = null;
                onAnimationFinished?.Invoke(finished);
                if (n != null)
                {
                    bool keepNut = nutOn;
                    Play(n, nl);
                    nutOn = keepNut;                        // talk -> idle van cam nut
                }
                cb?.Invoke();                               // goi cuoi cung de cb co the PlayAnimation tiep
            }
        }
        Apply();
    }

    // ================================================================
    //  AP DUNG POSE CHO TUNG BO PHAN
    // ================================================================
    void Apply()
    {
        if (root == null || clip == null) return;

        root.localScale = new Vector3(scale * (flipX ? -1f : 1f), scale, 1f);

        int len = Mathf.Max(1, clip.end - clip.start);
        int local = Mathf.Clamp((int)pos, 0, len - 1);
        float t = Mathf.Clamp01(pos - local);
        int f0 = clip.start + local;
        int f1 = f0 + 1;
        if (f1 >= clip.end) f1 = clipLoop ? clip.start : f0;
        if (f1 == f0) t = 0f;

        int shown = 0;

        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            if (f0 >= part.frames.Length) { part.image.enabled = false; continue; }

            Frame a = part.frames[f0];
            Frame b = part.frames[Mathf.Min(f1, part.frames.Length - 1)];

            bool vis = a.visible && a.img >= 0 && a.img < sprites.Count;
            part.image.enabled = vis;
            if (!vis) continue;
            shown++;

            if (part.curImg != a.img)
            {
                part.curImg = a.img;
                part.image.sprite = sprites[a.img];
                part.imgRt.sizeDelta = pixelSizes[a.img];
            }

            float x = Mathf.Lerp(a.x, b.x, t);
            float y = Mathf.Lerp(a.y, b.y, t);
            float sx = Mathf.Lerp(a.sx, b.sx, t);
            float sy = Mathf.Lerp(a.sy, b.sy, t);
            float kx = LerpAngle(a.kx, b.kx, t);
            float ky = LerpAngle(a.ky, b.ky, t);

            // ma tran reanim (he toa do y XUONG)  -- DAU DUONG (da sua)
            float rx = kx * Mathf.Deg2Rad;
            float ry = ky * Mathf.Deg2Rad;
            float m00 = Mathf.Cos(rx) * sx;
            float m10 = Mathf.Sin(rx) * sx;
            float m01 = -Mathf.Sin(ry) * sy;
            float m11 = Mathf.Cos(ry) * sy;

            // doi sang he toa do Unity (y LEN): M' = F * M * F
            float A = m00, B = -m01, C = -m10, D = m11;

            // tach M' = Rot(phi) * diag(S1,S2) * Rot(theta)
            float qe = (A + D) * 0.5f, qf = (A - D) * 0.5f;
            float qg = (C + B) * 0.5f, qh = (C - B) * 0.5f;
            float qq = Mathf.Sqrt(qe * qe + qh * qh);
            float qr = Mathf.Sqrt(qf * qf + qg * qg);
            float s1 = qq + qr, s2 = qq - qr;
            float a1 = Mathf.Atan2(qg, qf), a2 = Mathf.Atan2(qh, qe);
            float theta = (a2 - a1) * 0.5f;
            float phi = (a2 + a1) * 0.5f;

            part.node.anchoredPosition = new Vector2(x * positionScale - pivotOffset.x,
                                                     -(y * positionScale - pivotOffset.y));
            part.node.localRotation = Quaternion.Euler(0f, 0f, phi * Mathf.Rad2Deg);
            part.node.localScale = new Vector3(s1, s2, 1f);
            part.imgRt.localRotation = Quaternion.Euler(0f, 0f, theta * Mathf.Rad2Deg);
        }

        ApplyWallnut();

        if (!loggedQuads)
        {
            loggedQuads = true;
            Debug.Log("[CrazyDaveReanim] clip=" + clip.name + " [" + clip.start + "," + clip.end + ") bo phan dang hien=" + shown);
        }
    }

    // cu nut di theo ban tay Dave_handinghand
    void ApplyWallnut()
    {
        if (nutImage == null) return;

        Part hand = parts.Find(p => p.name == "Dave_handinghand");
        bool show = nutOn && hand != null && hand.image.enabled;
        nutImage.enabled = show;
        if (!show) return;

        var rt = nutImage.rectTransform;
        rt.anchoredPosition = hand.node.anchoredPosition + new Vector2(wallnutOffset.x, -wallnutOffset.y);
        rt.localScale = new Vector3(wallnutScale, wallnutScale, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, wallnutRotation);

        // xep lop
        Part front = parts.Find(p => p.name == wallnutBehindPart);
        if (front == null) return;
        int target = front.node.GetSiblingIndex();
        int current = rt.GetSiblingIndex();
        int want = current < target ? target - 1 : target;
        if (current != want) rt.SetSiblingIndex(want);
    }

    static float LerpAngle(float a, float b, float t)
    {
        float d = b - a;
        if (d > 180f) d -= 360f;
        else if (d < -180f) d += 360f;
        return a + d * t;
    }

    // ================================================================
    //  TAO HIERARCHY: Root -> (Part -> Image) x N
    // ================================================================
    void BuildHierarchy()
    {
        var rgo = new GameObject("DaveRoot", typeof(RectTransform));
        rgo.transform.SetParent(transform, false);
        root = (RectTransform)rgo.transform;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;

        foreach (var part in parts)
        {
            var ngo = new GameObject(part.name, typeof(RectTransform));
            ngo.transform.SetParent(root, false);
            part.node = (RectTransform)ngo.transform;
            part.node.anchorMin = part.node.anchorMax = new Vector2(0.5f, 0.5f);
            part.node.pivot = new Vector2(0.5f, 0.5f);
            part.node.sizeDelta = Vector2.zero;

            var igo = new GameObject("img", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            igo.transform.SetParent(part.node, false);
            part.imgRt = (RectTransform)igo.transform;
            part.imgRt.anchorMin = part.imgRt.anchorMax = new Vector2(0.5f, 0.5f);
            part.imgRt.pivot = new Vector2(0f, 1f);          // goc tren-trai = diem (x,y) cua reanim
            part.imgRt.anchoredPosition = Vector2.zero;
            part.imgRt.sizeDelta = new Vector2(10f, 10f);

            part.image = igo.GetComponent<Image>();
            part.image.raycastTarget = false;
            part.image.enabled = false;
        }
    }

    // ================================================================
    //  CAT ANH WALL-NUT TU ATLAS BO SUNG
    // ================================================================
    void BuildWallnut()
    {
        if (extraAtlasTexture == null || extraAtlasJson == null)
        {
            Debug.LogWarning("[CrazyDaveReanim] Chua keo atlas bo sung, khong dung duoc animation Wall-nut.");
            return;
        }

        var json = CrazyDaveJson.Parse(extraAtlasJson.text) as Dictionary<string, object>;
        float aw = extraAtlasTexture.width, ah = extraAtlasTexture.height;
        Dictionary<string, object> found = null;

        foreach (var r in (List<object>)json["resources"])
        {
            var rd = (Dictionary<string, object>)r;
            var attr = (Dictionary<string, object>)rd["attributes"];
            string id = ((string)attr["id"]).Split('|')[0];   // bo duoi "|960"

            if (id.StartsWith("ATLASIMAGE_"))
            {
                aw = ParseAttr(attr, "aw", aw);
                ah = ParseAttr(attr, "ah", ah);
            }
            else if (string.Equals(id, wallnutImageId, StringComparison.OrdinalIgnoreCase)
                     && rd.ContainsKey("atlasRect"))
            {
                found = (Dictionary<string, object>)rd["atlasRect"];
            }
        }

        if (found == null)
        {
            Debug.LogError("[CrazyDaveReanim] Khong thay " + wallnutImageId + " trong atlas bo sung.");
            return;
        }

        float w = F(found, "width", 0), h = F(found, "height", 0);
        float kx = extraAtlasTexture.width / aw, ky = extraAtlasTexture.height / ah;
        var rect = new Rect(F(found, "x", 0) * kx,
                            extraAtlasTexture.height - (F(found, "y", 0) + h) * ky,
                            w * kx, h * ky);
        nutSprite = Sprite.Create(extraAtlasTexture, rect, new Vector2(0.5f, 0.5f),
                                  100f, 0, SpriteMeshType.FullRect);

        var go = new GameObject("Wallnut", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(root, false);
        nutImage = go.GetComponent<Image>();
        nutImage.sprite = nutSprite;
        nutImage.raycastTarget = false;
        nutImage.enabled = false;
        nutImage.rectTransform.sizeDelta = new Vector2(w, h);
    }

    // ================================================================
    //  DOC ATLAS + CAT SPRITE
    // ================================================================
    void LoadAtlas()
    {
        var rootObj = CrazyDaveJson.Parse(atlasJson.text) as Dictionary<string, object>;
        var res = rootObj["resources"] as List<object>;

        atlasW = atlasTexture.width;
        atlasH = atlasTexture.height;
        foreach (var r in res)
        {
            var attr = (r as Dictionary<string, object>)["attributes"] as Dictionary<string, object>;
            string id = (string)attr["id"];
            if (id.StartsWith("ATLASIMAGE_"))
            {
                atlasW = ParseAttr(attr, "aw", atlasW);
                atlasH = ParseAttr(attr, "ah", atlasH);
                break;
            }
        }

        foreach (var r in res)
        {
            var rd = r as Dictionary<string, object>;
            var attr = rd["attributes"] as Dictionary<string, object>;
            string id = ((string)attr["id"]).ToUpperInvariant();
            if (!id.Contains("REANIM_CRAZYDAVE")) continue;
            if (!rd.ContainsKey("atlasRect")) continue;
            var ar = rd["atlasRect"] as Dictionary<string, object>;
            atlasRects.Add(new Rect(F(ar, "x", 0), F(ar, "y", 0), F(ar, "width", 0), F(ar, "height", 0)));
        }
    }

    void BuildSprites()
    {
        float kx = atlasTexture.width / atlasW;    // phong khi Unity import PNG nho hon file goc
        float ky = atlasTexture.height / atlasH;

        foreach (var r in atlasRects)
        {
            // atlas: goc tren-trai, y xuong  ->  Unity texture: goc duoi-trai, y len
            float px = r.x * kx;
            float pw = r.width * kx;
            float ph = r.height * ky;
            float py = atlasTexture.height - (r.y * ky) - ph;

            var rect = new Rect(px, py, pw, ph);
            var sp = Sprite.Create(atlasTexture, rect, new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);
            sprites.Add(sp);
            pixelSizes.Add(new Vector2(r.width, r.height));   // kich thuoc theo toa do reanim goc
        }
    }

    // ================================================================
    //  DOC REANIM JSON
    // ================================================================
    void LoadReanim()
    {
        var rootObj = CrazyDaveJson.Parse(reanimJson.text) as Dictionary<string, object>;
        fps = F(rootObj, "fps", 24f);
        var tracks = rootObj["tracks"] as List<object>;

        int minId = int.MaxValue;

        foreach (var to in tracks)
        {
            var td = to as Dictionary<string, object>;
            string name = (string)td["name"];
            var tr = td["transforms"] as List<object>;

            if (name.StartsWith("anim_"))
            {
                clips.Add(BuildClip(name, tr));
                continue;
            }

            var cur = new Frame { sx = 1f, sy = 1f, visible = true, img = -1 };
            var frames = new Frame[tr.Count];
            bool hasImage = false;

            for (int i = 0; i < tr.Count; i++)
            {
                var fd = tr[i] as Dictionary<string, object>;
                if (fd != null)
                {
                    cur.x = F(fd, "x", cur.x);
                    cur.y = F(fd, "y", cur.y);
                    cur.kx = F(fd, "kx", cur.kx);
                    cur.ky = F(fd, "ky", cur.ky);
                    cur.sx = F(fd, "sx", cur.sx);
                    cur.sy = F(fd, "sy", cur.sy);
                    if (fd.ContainsKey("f")) cur.visible = F(fd, "f", 0f) >= 0f;
                    if (fd.ContainsKey("i"))
                    {
                        cur.img = (int)F(fd, "i", -1f);
                        hasImage = true;
                        if (cur.img < minId) minId = cur.img;
                    }
                }
                frames[i] = cur;
            }

            if (hasImage) parts.Add(new Part { name = name, frames = frames });
        }

        if (minId == int.MaxValue) minId = 0;
        foreach (var p in parts)
            for (int i = 0; i < p.frames.Length; i++)
                if (p.frames[i].img >= 0) p.frames[i].img -= minId;

        SortClips();

        if (parts.Count == 0) Debug.LogError("[CrazyDaveReanim] Khong co track nao co anh.");
        if (atlasRects.Count == 0) Debug.LogError("[CrazyDaveReanim] Khong thay anh REANIM_CRAZYDAVE trong atlas json.");
        if (clips.Count == 0) Debug.LogError("[CrazyDaveReanim] Khong co clip anim_*.");
    }

    static readonly string[] ClipOrder = {
        "anim_enter", "anim_idle", "anim_blahblah", "anim_smalltalk", "anim_mediumtalk", "anim_crazy",
        "anim_blink", "anim_grab", "anim_enter_handing", "anim_idle_handing", "anim_talk_handing",
        "anim_enterup", "anim_leave" };

    void SortClips()
    {
        var sorted = new List<Clip>();
        foreach (var n in ClipOrder) { var c = FindClip(n); if (c != null) sorted.Add(c); }
        foreach (var c in clips) if (!sorted.Contains(c)) sorted.Add(c);
        clips.Clear();
        clips.AddRange(sorted);
    }

    static Clip BuildClip(string name, List<object> tr)
    {
        int state = 0, start = -1, end = tr.Count;
        for (int i = 0; i < tr.Count; i++)
        {
            var fd = tr[i] as Dictionary<string, object>;
            if (fd != null && fd.ContainsKey("f")) state = (int)F(fd, "f", 0f);
            if (state == 0 && start < 0) start = i;
            else if (state != 0 && start >= 0) { end = i; break; }
        }
        if (start < 0) start = 0;
        return new Clip { name = name, start = start, end = end };
    }

    Clip FindClip(string name)
    {
        foreach (var c in clips) if (c.name == name) return c;
        return null;
    }

    static float F(Dictionary<string, object> d, string key, float def)
    {
        object o;
        if (d.TryGetValue(key, out o) && o is double) return (float)(double)o;
        return def;
    }

    // thuoc tinh trong atlas json la chuoi ("aw":"1024")
    static float ParseAttr(Dictionary<string, object> d, string key, float def)
    {
        object o;
        if (!d.TryGetValue(key, out o)) return def;
        if (o is double) return (float)(double)o;
        float v;
        if (o is string && float.TryParse((string)o, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        return def;
    }

    // ================================================================
    //  PHIM TEST:  1 2 3 4 5 6 7 8 9 0 Q W E   |   Space = choi lai
    // ================================================================
    public static readonly string[] KeyLabels = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "Q", "W", "E" };

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
    static readonly UnityEngine.InputSystem.Key[] IsKeys = {
        UnityEngine.InputSystem.Key.Digit1, UnityEngine.InputSystem.Key.Digit2, UnityEngine.InputSystem.Key.Digit3,
        UnityEngine.InputSystem.Key.Digit4, UnityEngine.InputSystem.Key.Digit5, UnityEngine.InputSystem.Key.Digit6,
        UnityEngine.InputSystem.Key.Digit7, UnityEngine.InputSystem.Key.Digit8, UnityEngine.InputSystem.Key.Digit9,
        UnityEngine.InputSystem.Key.Digit0, UnityEngine.InputSystem.Key.Q, UnityEngine.InputSystem.Key.W,
        UnityEngine.InputSystem.Key.E };
    static readonly UnityEngine.InputSystem.Key[] IsPad = {
        UnityEngine.InputSystem.Key.Numpad1, UnityEngine.InputSystem.Key.Numpad2, UnityEngine.InputSystem.Key.Numpad3,
        UnityEngine.InputSystem.Key.Numpad4, UnityEngine.InputSystem.Key.Numpad5, UnityEngine.InputSystem.Key.Numpad6,
        UnityEngine.InputSystem.Key.Numpad7, UnityEngine.InputSystem.Key.Numpad8, UnityEngine.InputSystem.Key.Numpad9,
        UnityEngine.InputSystem.Key.Numpad0 };
#else
    static readonly KeyCode[] LegacyKeys = {
        KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6,
        KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0, KeyCode.Q, KeyCode.W, KeyCode.E };
    static readonly KeyCode[] LegacyPad = {
        KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5, KeyCode.Keypad6,
        KeyCode.Keypad7, KeyCode.Keypad8, KeyCode.Keypad9, KeyCode.Keypad0 };
#endif

    bool KeyPressed(int index)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return false;
        if (kb[IsKeys[index]].wasPressedThisFrame) return true;
        return index < IsPad.Length && kb[IsPad[index]].wasPressedThisFrame;
#else
        if (Input.GetKeyDown(LegacyKeys[index])) return true;
        return index < LegacyPad.Length && Input.GetKeyDown(LegacyPad[index]);
#endif
    }

    bool SpacePressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && kb.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    void HandleKeys()
    {
        int n = Mathf.Min(clips.Count, KeyLabels.Length);
        for (int i = 0; i < n; i++)
        {
            if (KeyPressed(i))
            {
                previewAll = false;
                Debug.Log("[CrazyDaveReanim] Phim " + KeyLabels[i] + " -> " + clips[i].name);
                Play(clips[i].name, keyLoop);
                return;
            }
        }
        if (clip != null && SpacePressed())
        {
            previewAll = false;
            bool keepNut = nutOn;
            Play(clip.name, keyLoop);
            nutOn = keepNut;
            Apply();
        }
    }

    void OnGUI()
    {
        if (!showDebugButtons || !loaded) return;
        GUILayout.BeginArea(new Rect(10, 10, 220, Screen.height - 20));
        for (int i = 0; i < clips.Count; i++)
        {
            string key = i < KeyLabels.Length ? "[" + KeyLabels[i] + "] " : "";
            if (GUILayout.Button(key + clips[i].name))
            {
                previewAll = false;
                Play(clips[i].name, keyLoop);
            }
        }
        if (GUILayout.Button("Idle handing + Wallnut"))
        {
            previewAll = false;
            PlayIdleHandingWallnut();
        }
        if (GUILayout.Button("Talk handing + Wallnut"))
        {
            previewAll = false;
            PlayTalkHandingWallnut();
        }
        GUILayout.EndArea();
    }
}

// =====================================================================
//  JSON parser nho gon (ten rieng de khong trung class khac trong project)
// =====================================================================
static class CrazyDaveJson
{
    public static object Parse(string s)
    {
        int i = 0;
        return Value(s, ref i);
    }

    static void Ws(string s, ref int i)
    {
        while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++;
    }

    static object Value(string s, ref int i)
    {
        Ws(s, ref i);
        char c = s[i];

        if (c == '{')
        {
            var d = new Dictionary<string, object>();
            i++; Ws(s, ref i);
            if (s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = Str(s, ref i);
                Ws(s, ref i);
                i++; // ':'
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // '}'
                break;
            }
            return d;
        }
        if (c == '[')
        {
            var l = new List<object>();
            i++; Ws(s, ref i);
            if (s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Value(s, ref i));
                Ws(s, ref i);
                if (s[i] == ',') { i++; continue; }
                i++; // ']'
                break;
            }
            return l;
        }
        if (c == '"') return Str(s, ref i);
        if (c == 't') { i += 4; return true; }
        if (c == 'f') { i += 5; return false; }
        if (c == 'n') { i += 4; return null; }

        int st = i;
        while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
        return double.Parse(s.Substring(st, i - st), CultureInfo.InvariantCulture);
    }

    static string Str(string s, ref int i)
    {
        i++; // dau "
        var sb = new StringBuilder();
        while (s[i] != '"')
        {
            char c = s[i++];
            if (c == '\\')
            {
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        sb.Append((char)Convert.ToInt32(s.Substring(i, 4), 16));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            else sb.Append(c);
        }
        i++; // dau " cuoi
        return sb.ToString();
    }
}