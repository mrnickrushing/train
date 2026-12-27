// Gradient sky with sun disc and glow, driven by globals from DayNightCycle, under real clouds from an HDRI
// (_SkyClouds, Tools/art/sky.py: r = light, g = cover) that take the hour's colours and drift.
Shader "Ironhorse/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _SkyTop, _SkyHorizon, _SkyGround, _SunColor;
            float4 _SunDir;
            float _StarAmount;
            sampler2D _SkyClouds;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(float4 v : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v);
                o.dir = v.xyz;
                return o;
            }
            float hash(float3 p) { return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453); }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 col = h > 0 ? lerp(_SkyHorizon.rgb, _SkyTop.rgb, pow(saturate(h), 0.45)) : lerp(_SkyHorizon.rgb, _SkyGround.rgb, saturate(-h * 4));
                float3 sd = normalize(_SunDir.xyz);
                float s = saturate(dot(d, sd));
                col += _SunColor.rgb * (pow(s, 900) * 6 + pow(s, 12) * 0.35 + pow(s, 3) * 0.12 * saturate(1 - h * 2));
                if (_StarAmount > 0 && h > 0)
                {
                    float3 cell = floor(d * 220);
                    float st = step(0.9975, hash(cell));
                    col += st * _StarAmount * saturate(h * 3);
                }
                if (h > 0)
                {
                    float2 uv = float2(atan2(d.x, d.z) * 0.1591549 + _Time.y * 0.00025, 1 - acos(saturate(h)) * 0.6366198);
                    float2 c = tex2Dlod(_SkyClouds, float4(uv, 0, 0)).rg;
                    // Lit tops take the sun, shaded bellies the sky; thin edges glow around the sun.
                    float day = 1 - saturate(_StarAmount * 1.1);
                    float3 lit = lerp(_SkyHorizon.rgb, 1, 0.45 * day) * (0.75 + 0.35 * day) + _SunColor.rgb * (0.10 + pow(s, 6) * 0.5);
                    float3 shade = lerp(_SkyTop.rgb, _SkyHorizon.rgb, 0.65) * 0.86;
                    float3 cloud = lerp(shade, lit, saturate(c.r * 1.5 - 0.25));
                    col = lerp(col, cloud, c.g * lerp(0.35, 0.92, day) * saturate(h * 9));
                }
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
