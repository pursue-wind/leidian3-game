Shader "Leidian/Flight Metal"
{
    Properties { _MainTex("Panels",2D)="white"{} _Color("Paint",Color)=(1,1,1,1) _Gloss("Gloss",Range(0,1))=.3 _Emission("Light",Range(0,2))=0 _Glass("Canopy",Float)=0 _SkyTex("Reflection",2D)="white"{} _HitFlash("Hit Flash",Range(0,1))=0 }
    SubShader {
        Tags { "RenderType"="Opaque" }
        Pass {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex,_SkyTex; float4 _MainTex_ST; fixed4 _Color; half _Gloss,_Emission,_Glass,_HitFlash;
            half _RailNight;
            struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 norm:TEXCOORD1;float3 world:TEXCOORD2;};
            v2f vert(appdata_base v) {v2f o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.norm=UnityObjectToWorldNormal(v.normal);o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);return o;}
            fixed4 frag(v2f i):SV_Target {
                half3 n=normalize(i.norm),v=normalize(_WorldSpaceCameraPos-i.world),l=normalize(half3(-.62,.67,-.41));
                half nd=saturate(dot(n,l));half3 pigment=tex2D(_MainTex,i.uv).rgb*_Color.rgb;
                half3 lit=pigment*(half3(.38,.43,.54)+nd*half3(.95,.80,.62)+_Emission);
                lit+=pow(saturate(dot(n,normalize(v+l))),lerp(12.,78.,_Gloss))*_Gloss*half3(1.,.86,.64);
                half fres=pow(1.-saturate(abs(dot(n,v))),2.6);
                lit+=fres*(_Gloss*half3(.26,.42,.58)+_Emission*half3(.45,.28,.12));
                if(_Glass>.5) {
                    half3 ray=reflect(-v,n);
                    half3 sky=tex2D(_SkyTex,float2(.5+ray.x*.46,.47+ray.y*.49)).rgb;
                    lit=lit*.34+sky*half3(.42,.52,.66)*(.50+.72*pow(1.-abs(dot(n,v)),2.));
                }
                lit*=lerp(half3(1.,1.,1.),half3(.32,.43,.57),_RailNight*saturate(1.-_Emission));
                lit=lerp(lit,half3(1.8,1.9,2.0),_HitFlash);
                float haze=saturate((distance(_WorldSpaceCameraPos,i.world)-150.)/1450.)*.68;
                half3 air=lerp(half3(.68,.75,.82),half3(.09,.14,.23),_RailNight);
                return fixed4(lerp(lit,air,haze),1);
            }
            ENDCG
        }
    }
}
