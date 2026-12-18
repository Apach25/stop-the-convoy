// Unlit particle shader for the URP 2D Renderer: texture * vertex color (the particle's color over lifetime),
// with an HDR intensity so additive fire and sparks cross the bloom threshold. Blend mode comes from the
// material (alpha: SrcAlpha/OneMinusSrcAlpha, additive: SrcAlpha/One). No LightMode tag, so the 2D Renderer
// draws it as SRPDefaultUnlit, sorted with sprites by sorting layer/order.
Shader "StopConvoy/Particle Unlit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Intensity ("HDR Intensity", Float) = 1
        // 1: the texture is premultiplied (simulated explosion flipbook: fire adds light, smoke covers).
        // Blend One / OneMinusSrcAlpha; the HDR boost then applies to the hot parts only.
        _Premul ("Premultiplied", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Intensity;
                half _Premul;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 c = t * i.color;
                if (_Premul > 0.5)
                {
                    half hot = smoothstep(0.45, 0.95, max(t.r, max(t.g, t.b)));
                    c.rgb *= i.color.a * (1 + (_Intensity - 1) * hot);
                    return c;
                }
                c.rgb *= _Intensity;
                return c;
            }
            ENDHLSL
        }
    }
}
