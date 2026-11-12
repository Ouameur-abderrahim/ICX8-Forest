Shader "ICX8/Forest Stream"
{
    Properties
    {
        _ShallowColor("Shallow water", Color) = (0.13, 0.44, 0.40, 1)
        _DeepColor("Deep water", Color) = (0.025, 0.18, 0.21, 1)
        _FlowSpeed("Current speed", Range(0, 2)) = 0.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "Stream"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _FlowSpeed;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half4 color : COLOR; half fog : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                float t = _Time.y * _FlowSpeed;
                float a = p.x * 3.7 + p.y * 2.1 - t * 3.0;
                float b = p.x * -1.8 + p.y * 5.3 - t * 2.2;
                float c = p.x * 9.2 + p.y * 6.4 - t * 5.1;
                float3 normalWS = normalize(float3(0.1 * cos(a) + 0.045 * cos(c), 1,
                    0.09 * cos(b) + 0.035 * cos(c)));
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1 - saturate(dot(view, normalWS)), 4);
                Light sun = GetMainLight();
                half specular = pow(saturate(dot(normalWS, normalize(view + sun.direction))), 100);
                half ripples = sin(a + sin(b) * 0.4) * 0.5 + 0.5;
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, input.color.r);
                color *= 0.78 + 0.22 * saturate(sun.direction.y);
                color += ripples * 0.025;
                color = lerp(color, half3(0.44, 0.67, 0.70), fresnel * 0.65);
                color += sun.color * specular * 0.65;
                // Fine pale ripples fade out at the soft shoreline.
                half crest = smoothstep(0.975, 1.0, ripples) * 0.065;
                color += crest;
                return half4(MixFog(color, input.fog), input.color.a * 0.94);
            }
            ENDHLSL
        }
    }
}
