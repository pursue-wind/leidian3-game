Shader "Leidian/Coastal Airspace"
{
    Properties { _MainTex ("Coast, fjord, aurora and city", 2D) = "white" {} _CourseTime ("Course seconds", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Background" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _CourseTime;
            struct Varying { float4 pos:SV_POSITION; float3 dir:TEXCOORD0; };
            Varying vert(appdata_base v)
            {
                Varying o; o.pos=UnityObjectToClipPos(v.vertex);
                o.dir=mul(unity_ObjectToWorld,v.vertex).xyz-_WorldSpaceCameraPos;
                return o;
            }
            half3 horizon(float2 uv, float2 tile)
            {
                return tex2D(_MainTex, (clamp(uv,.003,.997)+tile)*.5).rgb;
            }
            fixed4 frag(Varying i):SV_Target
            {
                float3 ray=normalize(i.dir);
                float2 uv = .5 + float2(atan2(ray.x,ray.z)*.41, asin(ray.y)*.66);
                uv.x += clamp(_WorldSpaceCameraPos.x*.00016,-.037,.037);
                float wet = (1.-smoothstep(.20,.47,uv.y));
                // Shallow ripples move the reflected highlights without moving the horizon.
                uv.x += wet*.0017*sin(uv.y*180.+_CourseTime*1.8+sin(uv.x*37.));
                uv.y += wet*.0012*sin(uv.x*60.+_CourseTime*2.2);
                half3 coast=horizon(uv,float2(0,1));
                half3 fjord=horizon(uv,float2(1,1));
                float fjordMix=smoothstep(18.,25.,_CourseTime);
                half3 colour=lerp(coast,fjord,fjordMix);
                float aurora=smoothstep(41.,48.,_CourseTime);
                float2 arcticUV=uv;
                arcticUV.x+=smoothstep(.54,.8,uv.y)*.007*sin(_CourseTime*.32+uv.y*13.);
                colour=lerp(colour,horizon(arcticUV,float2(0,0)),aurora);
                colour=lerp(colour,horizon(uv,float2(1,0)),smoothstep(60.,66.,_CourseTime));
                colour=lerp(colour,fjord,smoothstep(74.,80.,_CourseTime));
                colour=lerp(colour,coast,smoothstep(88.,94.,_CourseTime));
                return fixed4(colour,1.);
            }
            ENDCG
        }
    }
}
