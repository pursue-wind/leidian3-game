Shader "Leidian/Volumetric Fireball"
{
    Properties { _Tint("Core Color", Color) = (1,.52,.10,1) _Progress("Progress", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Transparent+14" "RenderType"="Transparent" }
        Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float3 local:TEXCOORD0; half3 norm:TEXCOORD1; float3 world:TEXCOORD2; };
            fixed4 _Tint; half _Progress;
            float hash3(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = hash3(i);
                float n100 = hash3(i + float3(1,0,0));
                float n010 = hash3(i + float3(0,1,0));
                float n110 = hash3(i + float3(1,1,0));
                float n001 = hash3(i + float3(0,0,1));
                float n101 = hash3(i + float3(1,0,1));
                float n011 = hash3(i + float3(0,1,1));
                float n111 = hash3(i + float3(1,1,1));
                float nx00 = lerp(n000, n100, f.x), nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x), nx11 = lerp(n011, n111, f.x);
                return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
            }
            v2f vert(appdata_base v)
            {
                v2f o;
                float n = noise3(v.vertex.xyz * 3.8 + float3(0, -_Time.y * 5.0, _Progress * 3.5));
                float disp = 1.0 + (n - 0.35) * (0.45 + _Progress * 0.55);
                float4 displaced = float4(v.vertex.xyz * disp, 1.0);
                o.pos = UnityObjectToClipPos(displaced);
                o.local = v.vertex.xyz;
                o.world = mul(unity_ObjectToWorld, displaced).xyz;
                o.norm = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float3 p = i.local * 4.5 + float3(0, -_Time.y * 4.5, _Progress * 2.5);
                float n = 0.6 * noise3(p) + 0.4 * noise3(p * 2.3 + 4.1);
                half3 viewDir = normalize(_WorldSpaceCameraPos - i.world);
                half rim = 1.0 - saturate(abs(dot(normalize(i.norm), viewDir)));
                float heat = saturate(1.15 - _Progress * 1.18 + (n - 0.45) * 0.85 - rim * 0.45);
                // Transition from blinding white-yellow -> fiery orange -> crimson ember -> dark billow smoke
                float3 smokeCol = float3(0.10, 0.08, 0.09);
                float3 midCol = _Tint.rgb * 1.55;
                float3 hotCol = float3(1.0, 0.98, 0.84) * 1.85;
                float3 col = lerp(smokeCol, midCol, smoothstep(0.15, 0.52, heat));
                col = lerp(col, hotCol, smoothstep(0.55, 0.92, heat));
                float alpha = saturate((1.0 - _Progress * 0.95) * (0.65 + n * 0.75)) * (1.0 - smoothstep(0.82, 1.0, _Progress));
                clip(alpha - 0.04);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
