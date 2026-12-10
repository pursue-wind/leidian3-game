Shader "Leidian/Laser Beam"
{
    Properties { _Tint("Beam Color", Color) = (.18,.92,1,1) _Alpha("Alpha", Range(0,2)) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent+12" "RenderType"="Transparent" }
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
            v2f vert(app v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float across = abs(i.uv.x * 2.0 - 1.0);
                float wave = 0.82 + 0.18 * sin(i.uv.y * 36.0 - _Time.y * 42.0);
                float core = exp(-across * across * 24.0);
                float halo = exp(-across * across * 3.8) * wave;
                float fadeEnds = smoothstep(0.0, 0.04, i.uv.y) * smoothstep(1.0, 0.94, i.uv.y);
                float3 col = lerp(_Tint.rgb * i.color.rgb, float3(1.0, 0.98, 0.94), saturate(core * 1.15));
                return fixed4(col * 1.65, saturate((core + halo * 0.72) * fadeEnds * _Alpha * i.color.a));
            }
            ENDCG
        }
    }
}
