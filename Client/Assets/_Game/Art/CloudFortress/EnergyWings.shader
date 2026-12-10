Shader "Leidian/Energy Wings"
{
    Properties { _Tint("Wing Color", Color) = (.20,.92,1,1) _Accent("Gold Core", Color) = (1,.86,.32,1) _Alpha("Alpha", Range(0,2)) = 1.1 }
    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            fixed4 _Tint, _Accent; half _Alpha;
            v2f vert(appdata_base v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                // Sleek Gundam/Macross swept plasma light-wing feathers with zero hard quad edges
                float x = i.uv.x; // 0 = wing root, 1 = wing tip
                float y = i.uv.y; // 0 = trailing tail, 1 = wing leading edge
                float taper = lerp(0.92, 0.18, x);
                float edgeMask = smoothstep(0.02, 0.22, x) * smoothstep(1.0, 0.28, x)
                               * smoothstep(0.02, 0.35, y) * smoothstep(1.0, 0.72, y);
                float rib = pow(sin(x * 32.0 - _Time.y * 18.0) * 0.5 + 0.5, 1.8);
                float stream = sin(y * 14.0 + _Time.y * 20.0 - x * 8.0) * 0.5 + 0.5;
                float lead = exp(-pow((y - 0.80) * 12.0, 2.0)) * smoothstep(0.0, 0.15, x) * smoothstep(1.0, 0.12, x);
                float plasma = (edgeMask * taper * (0.28 + 0.52 * rib * stream) + lead * 0.65);
                float3 col = lerp(_Tint.rgb, _Accent.rgb, saturate(lead * 0.9 + (1.0 - x) * 0.35));
                return fixed4(col * 1.15, saturate(plasma * _Alpha));
            }
            ENDCG
        }
    }
}
