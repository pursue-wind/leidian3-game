Shader "Leidian/Anamorphic Flare"
{
    Properties { _Tint("Flare Color", Color) = (1,.72,.28,1) _Alpha("Alpha", Range(0,2.5)) = 1.2 }
    SubShader
    {
        Tags { "Queue"="Transparent+18" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Tint; half _Alpha;
            v2f vert(app v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2.0-1.0; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float2 p = i.uv;
                float core = exp(-dot(p, p) * 26.0);
                // Classic cinematic horizontal anamorphic streak + subtle vertical star glint
                float hStreak = exp(-p.y * p.y * 140.0) * exp(-p.x * p.x * 2.8);
                float vStreak = exp(-p.x * p.x * 160.0) * exp(-p.y * p.y * 16.0) * 0.55;
                float halo = exp(-dot(p, p) * 5.2) * 0.45;
                float intensity = core * 1.4 + hStreak * 1.15 + vStreak + halo;
                float3 col = lerp(_Tint.rgb * i.color.rgb, float3(1.0, 0.99, 0.95), saturate(core + hStreak * 0.55));
                return fixed4(col * 1.6, saturate(intensity * _Alpha * i.color.a));
            }
            ENDCG
        }
    }
}
