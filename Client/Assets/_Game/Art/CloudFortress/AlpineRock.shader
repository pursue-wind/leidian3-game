Shader "Leidian/Alpine Rock"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Varying { float4 pos:SV_POSITION; float3 local:TEXCOORD0; half3 n:TEXCOORD1; float fog:TEXCOORD2; };
            Varying vert(appdata_base v)
            {
                Varying o; o.pos=UnityObjectToClipPos(v.vertex); o.local=v.vertex.xyz;
                o.n=UnityObjectToWorldNormal(v.normal);
                o.fog=saturate((distance(mul(unity_ObjectToWorld,v.vertex).xyz,_WorldSpaceCameraPos)-90.)/1100.);
                return o;
            }
            fixed4 frag(Varying i):SV_Target
            {
                float3 n=normalize(i.n);
                float vein=sin(i.local.z*.09+i.local.y*.23+sin(i.local.x*.07)*3.);
                float talus=sin(i.local.x*.32+i.local.y*.61+sin(i.local.z*.18)*5.);
                float fissure=.50+.22*vein+.16*talus+.12*sin(i.local.z*.8+vein*3.);
                float snow=smoothstep(57.,85.,i.local.y+n.y*19.+fissure*13.);
                float light=.45+.55*saturate(dot(n,normalize(float3(-.54,.77,-.36))));
                float3 c=lerp(float3(.18,.23,.23)*(.62+.7*fissure),float3(.78,.86,.91),snow)*light;
                return fixed4(lerp(c,float3(.47,.62,.72),i.fog*.69),1);
            }
            ENDCG
        }
    }
}
