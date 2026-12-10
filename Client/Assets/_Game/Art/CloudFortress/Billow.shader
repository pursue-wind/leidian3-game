Shader "Leidian/Vapour Billow"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct Varying { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            Varying vert(Input v)
            {
                Varying o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv*2.-1.; o.color=v.color; return o;
            }
            fixed4 frag(Varying i):SV_Target
            {
                float2 p=i.uv;
                float lobe=sin(p.x*8.+sin(p.y*5.))*cos(p.y*7.-p.x*3.);
                float d=dot(p,p)+.17*lobe+.06*sin(p.y*17.+p.x*8.);
                float density=1.-smoothstep(.22,.94,d);
                float shade=.84+.16*lobe+.12*p.y;
                return fixed4(i.color.rgb*shade, i.color.a*density);
            }
            ENDCG
        }
    }
}
