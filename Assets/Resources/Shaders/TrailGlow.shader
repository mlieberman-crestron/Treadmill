// Light painted on the path before a pace change: laid over the dirt in the pace's colour,
// with a pulse that runs toward the change line. uv.x = metres before the line.
// Lives in Resources so it is always included in player builds.
Shader "Treadmill/TrailGlow"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Intensity;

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
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // A wave of brightness every 12 m, running toward the line at about 8 m a second.
                float wave = sin((i.uv.x + _Time.y * 8.0) * 0.5236);
                float pulse = 0.55 + 0.45 * wave * wave;
                return fixed4(i.color.rgb, saturate(i.color.a * pulse * _Intensity));
            }
            ENDCG
        }
    }
    FallBack Off
}
