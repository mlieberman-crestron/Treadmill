// Vertex-coloured, sun plus sky light, real shadows from the sun, fog.
// Used for everything solid on the trail. The sun and sky light are worked out
// per corner (cheap); only the shadow is looked up per pixel.
// Lives in Resources so it is always included in player builds.
Shader "Treadmill/TrailVertexLit"
{
    Properties
    {
        _SkyLight ("Light from the sky", Color) = (0.52, 0.62, 0.80, 1)
        _GroundLight ("Light bounced off the ground", Color) = (0.30, 0.34, 0.24, 1)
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
            #pragma multi_compile_fwdbase
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            fixed4 _SkyLight;
            fixed4 _GroundLight;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed3 ambient : COLOR0;
                fixed3 sun : COLOR1;
                UNITY_FOG_COORDS(0)
                SHADOW_COORDS(1)
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                half3 n = UnityObjectToWorldNormal(v.normal);
                // Wrapped a little so faces turned from the sun are not black.
                half ndl = saturate(dot(n, _WorldSpaceLightPos0.xyz) * 0.8 + 0.2);
                o.sun = v.color.rgb * _LightColor0.rgb * ndl;
                o.ambient = v.color.rgb * lerp(_GroundLight.rgb, _SkyLight.rgb, n.y * 0.5 + 0.5);
                UNITY_TRANSFER_FOG(o, o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed shadow = SHADOW_ATTENUATION(i);
                fixed4 c = fixed4(i.ambient + i.sun * shadow, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }

        // Lets trees, rocks, bridges, hikers and animals cast shadows.
        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f
            {
                V2F_SHADOW_CASTER;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack Off
}
