Shader "Hidden/Combat/Viewmodel" {
    // First-person weapon / glove surface. Object-space triplanar detail (no UVs or tangents needed):
    // generated micro-normal + knurl normal, grunge masks, curvature-driven edge wear (worn coating -> bare metal),
    // cavity grime from vertex colour, and a heat glow driven by the global _VmHeat.
    // Vertex colour: r = edge-wear multiplier, g = knurl mask, b = cavity (1 open, 0 occluded), a = heat zone / gauge position.
    Properties {
        _BaseColor ("Base", Color) = (0.2,0.2,0.2,1)
        _Metallic ("Metallic", Range(0,1)) = 0.5
        _Smoothness ("Smoothness", Range(0,1)) = 0.5
        _EdgeColor ("Worn edge", Color) = (0.6,0.6,0.6,1)
        _EdgeMetal ("Worn edge metallic", Range(0,1)) = 1
        _EdgeSmooth ("Worn edge smoothness", Range(0,1)) = 0.7
        _Wear ("Wear", Range(0,2)) = 1
        _Grime ("Grime", Range(0,1)) = 0.5
        _NormalStrength ("Micro normal", Range(0,2)) = 0.6
        _KnurlStrength ("Knurl normal", Range(0,2)) = 1
        _Tiling ("Detail tiling", Float) = 9
        _KnurlTiling ("Knurl tiling", Float) = 260
        _Emission ("Emission", Color) = (0,0,0,0)
        _HeatMode ("Heat mode (0 zone, 1 gauge)", Float) = 0
        _Detail ("Detail masks", 2D) = "gray" {}
        _DetailNormal ("Detail normal", 2D) = "bump" {}
        _KnurlNormal ("Knurl normal", 2D) = "bump" {}
    }
    SubShader {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; half _Metallic; half _Smoothness;
            half4 _EdgeColor; half _EdgeMetal; half _EdgeSmooth; half _Wear; half _Grime;
            half _NormalStrength; half _KnurlStrength; float _Tiling; float _KnurlTiling;
            half4 _Emission; half _HeatMode;
        CBUFFER_END
        ENDHLSL

        Pass {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_DetailNormal); SAMPLER(sampler_DetailNormal);
            TEXTURE2D(_KnurlNormal); SAMPLER(sampler_KnurlNormal);
            float _VmHeat, _VmVent;

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; };
            struct Varyings {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;
                float3 positionOS:TEXCOORD2; float3 normalOS:TEXCOORD3; half4 color:COLOR; half fog:TEXCOORD4;
            };
            Varyings vert(Attributes i){
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.positionOS = i.positionOS.xyz; o.normalOS = i.normalOS; o.color = i.color;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }
            half2 RG(half4 t){ return t.rg * 2 - 1; }
            half4 frag(Varyings i):SV_Target{
                float3 pOS = i.positionOS; float3 nOS = normalize(i.normalOS);
                float3 w = pow(abs(nOS), 4); w /= (w.x + w.y + w.z);
                float2 uvX = pOS.zy * _Tiling, uvY = pOS.xz * _Tiling, uvZ = pOS.xy * _Tiling;
                half4 d = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uvX) * w.x
                        + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uvY) * w.y
                        + SAMPLE_TEXTURE2D(_Detail, sampler_Detail, uvZ) * w.z;
                // micro normal (UDN triplanar in object space)
                half2 tX = RG(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, uvX));
                half2 tY = RG(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, uvY));
                half2 tZ = RG(SAMPLE_TEXTURE2D(_DetailNormal, sampler_DetailNormal, uvZ));
                float3 n = nOS + (float3(0, tX.y, tX.x) * w.x + float3(tY.x, 0, tY.y) * w.y + float3(tZ.x, tZ.y, 0) * w.z) * _NormalStrength;
                half knurl = i.color.g;
                if (knurl > 0.01) {
                    float2 kX = pOS.zy * _KnurlTiling, kY = pOS.xz * _KnurlTiling, kZ = pOS.xy * _KnurlTiling;
                    half2 qX = RG(SAMPLE_TEXTURE2D(_KnurlNormal, sampler_KnurlNormal, kX));
                    half2 qY = RG(SAMPLE_TEXTURE2D(_KnurlNormal, sampler_KnurlNormal, kY));
                    half2 qZ = RG(SAMPLE_TEXTURE2D(_KnurlNormal, sampler_KnurlNormal, kZ));
                    n += (float3(0, qX.y, qX.x) * w.x + float3(qY.x, 0, qY.y) * w.y + float3(qZ.x, qZ.y, 0) * w.z) * (_KnurlStrength * knurl);
                }
                float3 normalWS = normalize(TransformObjectToWorldNormal(normalize(n)));

                // curvature from screen-space derivatives of the interpolated normal: bevels and rounded edges light up
                float3 gn = normalize(i.normalWS);
                float curv = length(fwidth(gn)) / max(length(fwidth(i.positionWS)), 1e-5);
                half edge = saturate((curv - 90.0) / 260.0) * i.color.r;
                half breakup = d.r * 0.75 + d.g * 0.45;
                half wear = smoothstep(0.42, 0.62, edge * _Wear * (0.35 + breakup));
                // scattered scuffs on flat areas too
                wear = max(wear, smoothstep(0.86, 0.95, d.b) * 0.55 * _Wear * i.color.r);

                half cavity = i.color.b;
                half grime = saturate((1 - cavity) * 0.9 + (d.a - 0.55) * 0.6) * _Grime;
                half3 albedo = _BaseColor.rgb * (0.86 + 0.28 * d.g);
                albedo = lerp(albedo, _EdgeColor.rgb * (0.85 + 0.3 * d.g), wear);
                albedo *= 1 - grime * 0.55;
                half metallic = lerp(_Metallic, _EdgeMetal, wear);
                half smooth = lerp(_Smoothness * (0.78 + 0.32 * d.g), _EdgeSmooth, wear);
                smooth *= 1 - grime * 0.45;
                smooth = lerp(smooth, smooth * 0.82, smoothstep(0.55, 0.9, d.b)); // fine scratches dull the coat

                // heat: zone glow on metal (vertex a = weight) or segmented gauge (vertex a = position along the strip)
                half heat = saturate(_VmHeat);
                half pulse = _VmVent > 0.5 ? (0.75 + 0.25 * sin(_Time.y * 38)) : 1;
                half3 hot = lerp(half3(1.0, 0.18, 0.03), half3(1.0, 0.62, 0.25), heat);
                half3 emission = _Emission.rgb;
                if (_HeatMode > 0.5) {
                    half cell = frac(i.color.a * 8 + 0.0001);
                    half fill = smoothstep(i.color.a - 0.02, i.color.a + 0.02, heat * 1.02);
                    half gap = smoothstep(0.0, 0.12, cell) * smoothstep(1.0, 0.88, cell);
                    emission += hot * (0.012 + 7.0 * fill * fill) * pulse * (0.35 + 0.65 * gap);
                    albedo = half3(0.018, 0.013, 0.011); metallic = 0; smooth = 0.9;
                } else {
                    emission += hot * (i.color.a * heat * heat * 3.5) * pulse;
                }

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = normalWS;
                input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                input.shadowCoord = float4(0, 0, 0, 0);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(normalWS);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);
                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo; s.metallic = metallic; s.smoothness = smooth; s.specular = 0;
                s.normalTS = half3(0, 0, 1); s.emission = emission;
                s.occlusion = lerp(1, 0.55 + 0.45 * cavity, 0.85); s.alpha = 1;
                half4 c = UniversalFragmentPBR(input, s);
                c.rgb = MixFog(c.rgb, i.fog);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS:POSITION):SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag(float4 positionCS:SV_POSITION):SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; };
            struct V { float4 positionCS:SV_POSITION; float3 normalWS:TEXCOORD0; };
            V vert(A i){ V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(V i):SV_Target {
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct = PackNormalOctQuadEncode(n);
                float2 rem = saturate(oct * 0.5 + 0.5);
                return half4(PackFloat2To888(rem), 0);
                #else
                return half4(n, 0);
                #endif
            }
            ENDHLSL
        }
    }
    Fallback Off
}
