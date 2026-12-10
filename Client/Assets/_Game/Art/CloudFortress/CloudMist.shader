Shader "Leidian/Cloud Mist"
{
    Properties { _Tint("Mist Color", Color) = (1,.92,.84,.35) }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct app { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Tint;
            v2f vert(app v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2.0-1.0; o.color=v.color; return o; }
            fixed4 frag(v2f i):SV_Target
            {
                float r = dot(i.uv, i.uv);
                float soft = exp(-r * 2.8) * smoothstep(1.0, 0.25, r);
                return fixed4(_Tint.rgb * i.color.rgb, soft * _Tint.a * i.color.a);
            }
            ENDCG
        }
    }
}
