// The sea beside a coast trail: turquoise close in, deep blue farther out,
// fading into the horizon haze, with slow swells and the odd whitecap.
// Colour comes from where the water is in the world, so the mesh can be a few
// huge triangles. Lives in Resources so it is always included in player builds.
Shader "Treadmill/TrailOcean"
{
    Properties
    {
        _Shallow ("Shallow water", Color) = (0.13, 0.70, 0.72, 1)
        _Deep ("Deep water", Color) = (0.04, 0.30, 0.56, 1)
        _Haze ("Horizon haze", Color) = (0.78, 0.86, 0.93, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Shallow;
            fixed4 _Deep;
            fixed4 _Haze;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.world.xz;
                // Bend the pattern so the swells never line up into a grid.
                p += 14.0 * sin(p.yx * 0.011 + 1.7) + 5.0 * sin(p.yx * 0.037);
                float dist = length(i.world - _WorldSpaceCameraPos);
                float t = _Time.y;
                float swell = sin(p.x * 0.045 + p.y * 0.06 + t * 0.7) * 0.5
                    + sin(p.x * 0.11 - p.y * 0.07 + t * 1.1) * 0.3
                    + sin(p.x * 0.23 + p.y * 0.31 - t * 1.9) * 0.2;
                float close = 1.0 - smoothstep(60.0, 1100.0, dist);
                float3 c = lerp(_Deep.rgb, _Shallow.rgb, close * close);
                float detail = 1.0 - smoothstep(300.0, 2500.0, dist);
                c *= 1.0 + 0.08 * swell * detail;
                float cap = smoothstep(0.86, 1.0, swell) * detail;
                c = lerp(c, float3(0.95, 0.98, 1.0), cap * 0.3);
                c = lerp(c, _Haze.rgb, smoothstep(1000.0, 6000.0, dist) * 0.92);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
