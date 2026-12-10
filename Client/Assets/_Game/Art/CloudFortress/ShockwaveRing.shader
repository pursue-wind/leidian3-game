Shader "Leidian/Shockwave Ring"
{
    Properties { _Tint("Ring Color", Color) = (1,.65,.2,1) _Alpha("Alpha", Range(0,2)) = 1 _Thickness("Thickness", Range(0.02,0.4)) = 0.14 }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Tint; half _Alpha, _Thickness;
            v2f vert(app v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2.-1.; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float r = length(i.uv);
                float edge = 1.0 - smoothstep(0.88, 1.0, r);
                float ring = exp(-pow((r - 0.72) / max(0.02, _Thickness), 2.0));
                float inner = exp(-pow((r - 0.48) / max(0.03, _Thickness * 0.65), 2.0)) * 0.45;
                float core = exp(-r * r * 10.0) * 0.35;
                float angle = atan2(i.uv.y, i.uv.x);
                float ripple = 0.82 + 0.18 * sin(angle * 12.0 + _Time.y * 14.0);
                float intensity = (ring * ripple + inner + core) * edge;
                float3 col = lerp(_Tint.rgb * i.color.rgb, float3(1.0, 0.98, 0.92), saturate(ring * 0.75 + core));
                return fixed4(col * 1.45, saturate(intensity * _Alpha * i.color.a));
            }
            ENDCG
        }
    }
}
