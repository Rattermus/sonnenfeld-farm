// Abdunklung (Tageszeit/Wetter) mit Lichtmaske: wo die Maske hell ist (Laternenlicht),
// wird mit _Lit statt mit _Color multipliziert. So wird das beleuchtete Feld gar nicht erst
// stark abgedunkelt – keine Farbverluste wie beim nachträglichen Aufhellen.
Shader "Hidden/FarmSpiel/MultiplyLit"
{
    Properties
    {
        _MainTex ("Mask", 2D) = "black" {}
        _Color ("Dark", Color) = (1, 1, 1, 1)
        _Lit ("Lit", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            Blend DstColor Zero
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Color;
            float4 _Lit;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag (v2f i) : SV_Target
            {
                float m = tex2D(_MainTex, i.uv).a;
                return float4(lerp(_Color.rgb, _Lit.rgb, m), 1);
            }
            ENDCG
        }
    }
}
