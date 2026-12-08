// Hellt das Bild darunter auf (Ergebnis = Bild * (1 + Farbe * Maske)) – wie eine Lichtquelle:
// Boden und Pflanzen werden sichtbar statt nur orange überstrahlt. Maske = Alpha der Textur.
Shader "Hidden/FarmSpiel/Brighten"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always Cull Off ZWrite Off
            Blend DstColor One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Color;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; return o; }
            float4 frag (v2f i) : SV_Target
            {
                float m = tex2D(_MainTex, i.uv).a * _Color.a;
                return float4(_Color.rgb * m, 1);
            }
            ENDCG
        }
    }
}
