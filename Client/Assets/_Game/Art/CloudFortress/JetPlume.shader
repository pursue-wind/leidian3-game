Shader "Leidian/Jet Plume"
{
    Properties { _Tint ("Flame", Color) = (1,.35,.06,1) _Reheat ("Blue afterburner", Range(0,1)) = 0 }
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
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            fixed4 _Tint;
            half _Reheat;
            v2f vert(appdata_base v) { v2f o; o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.texcoord; return o; }
            float hash(float2 p) { return frac(sin(dot(p,float2(19.37,58.79)))*4375.51); }
            float noise(float2 p) {
                float2 i=floor(p), f=frac(p); f=f*f*(3.-2.*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1.),f.x),f.y);
            }
            fixed4 frag(v2f i):SV_Target {
                float t=1.-i.uv.y;
                float2 q=float2(i.uv.x*7.,t*13.-_Time.y*9.);
                float n=.55*noise(q)+.30*noise(q*2.13)+.15*noise(q*4.51);
                float x=(i.uv.x-.5)*2.+(noise(float2(t*10.-_Time.y*6.,3.))-.5)*.40*t;
                float width=.27+.48*t+.23*n;
                float body=exp2(-4.1*x*x/(width*width));
                float grains=lerp(1.,smoothstep(.13,.85,n)*1.6,t);
                float hot=body*saturate(1.35-1.32*t)*(.76+.40*n);
                float opacity=saturate(body*(1.-t)*grains*1.8)*smoothstep(0.,.022,t);
                float3 colour = lerp(_Tint.rgb,float3(1.,.95,.72),smoothstep(.18,.88,hot));
                if (_Reheat > .5)
                {
                    float axial = 1. - t;
                    float radius = .36 + .42 * axial + .08 * sin(t * 29. - _Time.y * 11.);
                    float core = exp2(-6.5 * x*x / (radius*radius));
                    float diamonds = .5 + .5 * cos(t * 33. - abs(x)*6. - _Time.y*3.);
                    colour = lerp(_Tint.rgb,float3(.98,.99,1.),saturate(core*(.6+.52*diamonds)+axial*.32));
                    colour = lerp(colour,float3(1.,.78,.48),axial*axial*.44);
                    opacity = saturate(exp2(-3.8*x*x/(radius*radius)) * sqrt(axial) * (1.1+.3*n));
                }
                return fixed4(colour,opacity);
            }
            ENDCG
        }
    }
}
