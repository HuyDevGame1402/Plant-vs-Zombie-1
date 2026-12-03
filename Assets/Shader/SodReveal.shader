Shader "Custom/SodReveal"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        // Vị trí mép phải (local space của sprite, đơn vị Unity). Phần x > _ClipX bị ẩn.
        _ClipX ("Clip X (local)", Float) = 100000
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "DisableBatching" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float _ClipX;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
                float  lx    : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.lx = v.vertex.x;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Độ rộng 1 pixel màn hình theo local x -> khử răng cưa mép cắt.
                float fw = max(fwidth(i.lx), 1e-5);
                float edge = saturate((_ClipX - i.lx) / fw + 0.5);

                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.a *= edge;
                c.rgb *= c.a; // premultiplied alpha
                return c;
            }
            ENDCG
        }
    }
}
