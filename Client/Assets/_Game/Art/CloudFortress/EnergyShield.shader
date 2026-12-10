Shader "Leidian/Energy Shield"
{
    Properties { _Tint("Shield Color", Color) = (.12,.82,1,1) _Alpha("Alpha", Range(0,1.5)) = .62 _Hit("Hit Pulse", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float3 local:TEXCOORD0; half3 norm:TEXCOORD1; float3 world:TEXCOORD2; };
            fixed4 _Tint; half _Alpha, _Hit;
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.norm = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                half3 n = normalize(i.norm);
                half3 v = normalize(_WorldSpaceCameraPos - i.world);
                half fres = pow(1.0 - saturate(abs(dot(n, v))), 2.2);
                float scan = 0.5 + 0.5 * sin(i.local.y * 28.0 - _Time.y * 7.0);
                float gridA = abs(sin((i.local.x + i.local.z) * 18.0));
                float gridB = abs(sin((i.local.x - i.local.z) * 18.0 + i.local.y * 12.0));
                float hex = smoothstep(0.84, 0.98, max(gridA, gridB));
                float pulse = 0.75 + 0.25 * sin(_Time.y * 5.0 + i.local.z * 8.0);
                float intensity = (fres * 1.35 + hex * 0.45 + scan * 0.14) * pulse + _Hit * 0.95;
                float3 col = lerp(_Tint.rgb, float3(1.0, 0.96, 0.88), saturate(fres * 0.55 + _Hit * 0.8));
                return fixed4(col * 1.3, saturate(intensity * _Alpha));
            }
            ENDCG
        }
    }
}
