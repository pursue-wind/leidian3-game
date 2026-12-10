Shader "Leidian/Cinema PostFx"
{
    Properties
    {
        _MainTex ("Screen", 2D) = "white" {}
        _BloomIntensity ("Bloom", Range(0, 2)) = 0.72
        _BloomThreshold ("Threshold", Range(0.4, 1.2)) = 0.68
        _Chromatic ("Chromatic", Range(0, 0.04)) = 0.0
        _RadialBlur ("Radial Blur", Range(0, 0.06)) = 0.0
        _Contrast ("Contrast", Range(0.8, 1.4)) = 1.09
        _Saturation ("Saturation", Range(0.8, 1.5)) = 1.14
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            half _BloomIntensity, _BloomThreshold, _Chromatic, _RadialBlur, _Contrast, _Saturation;

            half3 SampleBright(float2 uv)
            {
                half3 c = tex2D(_MainTex, uv).rgb;
                half lum = dot(c, half3(0.2126, 0.7152, 0.0722));
                half soft = saturate((lum - _BloomThreshold) / max(0.05, 1.0 - _BloomThreshold));
                return c * (soft * soft);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 centerDir = uv - 0.5;
                float dist = length(centerDir);
                // Protect the 4 HUD corner zones from radial blur / RGB split so UI text stays 100% razor-sharp!
                float hudSafe = 1.0 - smoothstep(0.32, 0.50, max(abs(centerDir.x), abs(centerDir.y)));
                float fxMask = lerp(0.12, 1.0, hudSafe);

                // 1. Chromatic Aberration (crisp cinematic RGB split on action zone, clean HUD corners)
                float ca = _Chromatic * (0.25 + dist * 1.15) * fxMask;
                half3 col;
                if (ca > 0.0002)
                {
                    float2 shift = centerDir * ca;
                    col.r = tex2D(_MainTex, uv + shift).r;
                    col.g = tex2D(_MainTex, uv).g;
                    col.b = tex2D(_MainTex, uv - shift).b;
                }
                else
                {
                    col = tex2D(_MainTex, uv).rgb;
                }

                // 2. Radial Speed Motion Blur (tunnel speed sensation in mid-ring without smearing HUD corners)
                float rb = _RadialBlur * fxMask;
                if (rb > 0.0005 && dist > 0.12)
                {
                    float2 stepUv = centerDir * (rb * dist);
                    half3 blurSum = col;
                    blurSum += tex2D(_MainTex, uv - stepUv * 0.5).rgb;
                    blurSum += tex2D(_MainTex, uv - stepUv * 1.0).rgb;
                    blurSum += tex2D(_MainTex, uv - stepUv * 1.5).rgb;
                    col = lerp(col, blurSum * 0.25, saturate(dist * 1.25));
                }

                // 3. Clean AAA Cinema Soft Bloom (glows bright plasma/fire without muddying the sky)
                float2 px = _MainTex_TexelSize.xy;
                half3 bloom = half3(0, 0, 0);
                bloom += SampleBright(uv + float2( 2.5,  2.0) * px) * 0.15;
                bloom += SampleBright(uv + float2(-2.5,  2.0) * px) * 0.15;
                bloom += SampleBright(uv + float2( 2.5, -2.0) * px) * 0.15;
                bloom += SampleBright(uv + float2(-2.5, -2.0) * px) * 0.15;
                bloom += SampleBright(uv + float2( 7.5,  0.0) * px) * 0.10;
                bloom += SampleBright(uv + float2(-7.5,  0.0) * px) * 0.10;
                bloom += SampleBright(uv + float2( 0.0,  5.5) * px) * 0.10;
                bloom += SampleBright(uv + float2( 0.0, -5.5) * px) * 0.10;

                col += bloom * _BloomIntensity;

                // 4. Clean Filmic Contrast + Crisp Saturation
                half luma = dot(col, half3(0.2126, 0.7152, 0.0722));
                col = lerp(half3(luma, luma, luma), col, _Saturation);
                col = (col - 0.5) * _Contrast + 0.5;
                col = max(half3(0, 0, 0), col);
                col = (col * (2.51 * col + 0.03)) / (col * (2.43 * col + 0.59) + 0.14);

                half vig = 1.0 - smoothstep(0.62, 1.18, dist) * 0.18;
                return fixed4(col * vig, 1.0);
            }
            ENDCG
        }
    }
}
