// Streams and the lake: see-through blue with moving ripples and sparkles.
// The mesh gives the base colour (alpha = how much white water) and uv = (across, along).
// Lives in Resources so it is always included in player builds.
Shader "Treadmill/TrailWater"
{
    Properties
    {
        _Flow ("Flow speed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            float _Flow;

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR0;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Flow;
                float w1 = sin(i.uv.y * 2.3 + t * 3.1 + sin(i.uv.x * 4.0 + t) * 1.3);
                float w2 = sin(i.uv.y * 5.1 + t * 4.7 + i.uv.x * 2.0);
                float ripple = w1 * w2;
                float foam = i.color.a;
                fixed3 c = i.color.rgb * (1.0 + 0.14 * ripple);
                c += smoothstep(0.72, 1.0, ripple) * 0.3;
                c = lerp(c, fixed3(0.93, 0.97, 1.0), foam * (0.55 + 0.45 * w1));
                fixed4 col = fixed4(c, lerp(0.8, 0.95, foam));
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    FallBack Off
}
