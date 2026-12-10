Shader "Leidian/Lightning Arc"
{
    Properties
    {
        _Tint("Arc Color", Color) = (.18,.78,1,1)
        _Core("Core Color", Color) = (1,1,1,1)
        _Alpha("Alpha", Range(0, 2.5)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent+16" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct app { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            fixed4 _Tint, _Core;
            half _Alpha;

            v2f vert(app v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = floor(_Time.y * 28.0);
                float jag1 = sin(i.uv.y * 28.0 + t * 4.3) * 0.16;
                float jag2 = sin(i.uv.y * 64.0 - t * 9.7) * 0.07;
                float across = abs((i.uv.x * 2.0 - 1.0) + jag1 + jag2);

                float core = exp(-across * across * 32.0);
                float midGlow = exp(-across * across * 7.0);
                float darkRim = exp(-across * across * 2.6);
                float surge = 0.82 + 0.18 * sin(i.uv.y * 20.0 - _Time.y * 55.0);
                float endFade = smoothstep(0.0, 0.03, i.uv.y) * smoothstep(1.0, 0.96, i.uv.y);

                // Deep electric violet-indigo contrast halo -> brilliant cyan -> blinding white plasma core!
                float3 rimCol = float3(0.18, 0.12, 0.68);
                float3 electricCol = lerp(rimCol, _Tint.rgb * i.color.rgb * 1.45, saturate(midGlow * 1.3));
                float3 col = lerp(electricCol, _Core.rgb * 1.6, saturate(core * 1.3));
                float alpha = saturate((core * 1.2 + midGlow * 0.95 + darkRim * 0.65) * surge * endFade * _Alpha * i.color.a);
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
