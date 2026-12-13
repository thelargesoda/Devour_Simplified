Shader "Custom/RemoveWhite"
{
    Properties
    {
        _MainTex ("Video Texture", 2D) = "white" {}
        _Color ("Tint Color", Color) = (1, 1, 1, 1)
        _Threshold ("White Threshold", Range(0, 1)) = 0.25
        _Smoothness ("Edge Smoothness", Range(0.001, 0.5)) = 0.05
        _Strength ("Removal Strength", Range(1, 5)) = 2.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float2 uv : TEXCOORD0;
                float4 vertex : SV_POSITION;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            float _Threshold;
            float _Smoothness;
            float _Strength;

            v2f vert (appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv) * _Color;

                // How "white" the pixel is: 1.0 means all RGB channels are near 1.0
                float minChannel = min(col.r, min(col.g, col.b));
                float maxChannel = max(col.r, max(col.g, col.b));
                float whiteness = saturate(minChannel - (maxChannel - minChannel) * 0.5);

                // Invert so pure white = 0 (transparent), dark/colored areas = higher value
                float nonWhite = 1.0 - whiteness;

                // Push values near white harder toward 0 using _Strength
                float mask = smoothstep(_Threshold, _Threshold + _Smoothness, nonWhite);
                col.a *= pow(mask, _Strength);

                return col;
            }
            ENDCG
        }
    }
}