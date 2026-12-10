Shader "Leidian/Reheat Disc"
{
    SubShader
    {
        Tags{"Queue"="Transparent" "RenderType"="Transparent"}
        Pass{
            Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 frag(v2f_img i):SV_Target
            {
                float2 xy=i.uv*2.-1.; float r=length(xy);clip(1.-r);
                float theta=atan2(xy.y,xy.x);
                float ribs=.5+.5*cos(theta*30.);
                float circles=.5+.5*cos(r*78.);
                float hot=saturate(1.-r*.78+circles*ribs*.26);
                float3 c=lerp(float3(1.,.19,.028),float3(1.,.94,.61),pow(hot,2.3));
                c*=.67+.33*smoothstep(.02,.5,circles+ribs);
                c+=.22*exp(-14.*r*r)*(1.+.12*sin(_Time.y*16.));
                return fixed4(c,saturate((1.-r)*20.));
            }
            ENDCG
        }
    }
}
