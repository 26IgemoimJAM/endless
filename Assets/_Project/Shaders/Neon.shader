// Unlit vertex-colour shader for the game's immediate-mode geometry.
// Colours may be HDR (> 1) so bright greens feed bloom. NeonCanvas pulls each primitive
// slightly toward the camera in drawing order; with ZTest Less that keeps canvas-style
// painter ordering on coplanar shapes, while real 3D shapes still occlude by depth.
Shader "Endless/Neon"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1
        [NoScaleOffset] _FontA ("Menu font atlas", 2D) = "white" {}
        [NoScaleOffset] _FontB ("Digit font atlas", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Neon"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest Less
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Intensity;
            CBUFFER_END
            TEXTURE2D(_FontA); SAMPLER(sampler_FontA);
            TEXTURE2D(_FontB); SAMPLER(sampler_FontB);

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float3 uv : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.color = i.color;
                o.uv = i.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half alpha = i.color.a;
                // uv.z picks the font atlas: 0 = plain shape, 1 = menu, 2 = digits.
                if (i.uv.z > .5)
                {
                    half a = SAMPLE_TEXTURE2D_LOD(_FontA, sampler_FontA, i.uv.xy, 0).a;
                    half b = SAMPLE_TEXTURE2D_LOD(_FontB, sampler_FontB, i.uv.xy, 0).a;
                    alpha *= i.uv.z > 1.5 ? b : a;
                    clip(alpha - .004); // empty texels must not write depth
                }
                return half4(i.color.rgb * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
}
