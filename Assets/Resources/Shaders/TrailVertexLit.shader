// Vertex-coloured, one directional light, fog. Used for everything on the trail.
// Lives in Resources so it is always included in player builds.
Shader "Treadmill/TrailVertexLit"
{
    Properties
    {
        _Ambient ("Ambient", Color) = (0.45, 0.5, 0.6, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"

            fixed4 _Ambient;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR0;
                UNITY_FOG_COORDS(0)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                half ndl = saturate(dot(n, _WorldSpaceLightPos0.xyz) * 0.6 + 0.4);
                fixed3 light = _Ambient.rgb + _LightColor0.rgb * ndl;
                o.color = fixed4(v.color.rgb * light, 1);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = i.color;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
