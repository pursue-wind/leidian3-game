Shader "Leidian/Flight Glow"
{
    Properties { _Tint ("Radiance",Color) = (1,.35,.08,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Tint;
            v2f vert(app v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2.-1.; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target {
                float r=dot(i.uv,i.uv);
                float glow=saturate(exp2(-5.*r)-.032);
                return fixed4(lerp(_Tint.rgb*i.color.rgb,float3(1.,.97,.87),saturate(1.-7.*r)),glow*i.color.a);
            }
            ENDCG
        }
    }
}
