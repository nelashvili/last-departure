Shader "Hidden/Combat/ViewmodelGlass" {
    // Reflex-sight lens: additive coated glass (faint tint + fresnel sheen + environment reflection). Never occludes the sight picture.
    Properties { _Tint ("Tint", Color) = (0.25,0.55,0.6,1) _Strength ("Strength", Float) = 0.12 }
    SubShader {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass {
            Name "Glass"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; half _Strength;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1; };
            V vert(A i){ V o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz); o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(V i):SV_Target {
                float3 n = normalize(i.normalWS); float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                if (dot(n, v) < 0) n = -n;
                half f = pow(1 - saturate(dot(n, v)), 4);
                half3 refl = GlossyEnvironmentReflection(reflect(-v, n), 0.15h, 1.0h);
                half3 c = _Tint.rgb * _Strength * (0.35 + 2.5 * f) + refl * (0.04 + 0.5 * f);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
