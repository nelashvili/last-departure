// Vertex-coloured lit shader for the procedural cast. One material serves every body and prop:
// rgb = albedo (sRGB), alpha = surface class (0 skin, 1 cloth, 2 leather, 3 paint, 4 metal/glass,
// 5 hair, 6 gloss/eyes, 7 emissive). A small tiling detail map (RG = slope, B = cavity) adds fabric weave and grain.
Shader "Cast/Figure"
{
    Properties
    {
        _Detail("Detail (RG slope, B cavity)", 2D) = "gray" {}
        _Glow("Emissive gain", Float) = 4
        _Tint("Global tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
        CBUFFER_START(UnityPerMaterial)
            float4 _Detail_ST;
            half _Glow;
            half4 _Tint;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 tangentOS:TANGENT; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings {
                float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 tangentWS:TEXCOORD2;
                half4 color:TEXCOORD3; float2 uv:TEXCOORD4; half fog:TEXCOORD5; half3 vertexLight:TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings vert(Attributes i){
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i); UNITY_TRANSFER_INSTANCE_ID(i,o);
                VertexPositionInputs p=GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n=GetVertexNormalInputs(i.normalOS,i.tangentOS);
                o.positionCS=p.positionCS; o.positionWS=p.positionWS; o.normalWS=n.normalWS;
                o.tangentWS=half4(n.tangentWS, i.tangentOS.w*GetOddNegativeScale());
                o.color=half4(SRGBToLinear(i.color.rgb)*_Tint.rgb, i.color.a);
                o.uv=i.uv; o.fog=ComputeFogFactor(p.positionCS.z);
                o.vertexLight=VertexLighting(p.positionWS,n.normalWS);
                return o;
            }
            half4 frag(Varyings i):SV_Target{
                UNITY_SETUP_INSTANCE_ID(i);
                int k=(int)round(i.color.a*7.0);
                // per class: x metallic, y smoothness, z detail strength, w detail tiling
                half4 c = k==0?half4(0,.3,.04,22): k==1?half4(0,.2,.3,40): k==2?half4(0,.42,.08,18): k==3?half4(.3,.5,.15,6):
                          k==4?half4(.7,.62,.03,2): k==5?half4(0,.38,.6,1): k==6?half4(0,.53,0,1): half4(0,.6,0,1);
                float2 uv=i.uv*c.w;
                if(k==5) uv=float2(i.uv.x*38.0, i.uv.y*2.5);
                half4 d=SAMPLE_TEXTURE2D(_Detail,sampler_Detail,uv);
                half2 slope=(d.rg*2-1)*c.z;
                half3 nTS=normalize(half3(slope,1));
                float3 bit=i.tangentWS.w*cross(i.normalWS,i.tangentWS.xyz);
                half3 nWS=NormalizeNormalPerPixel(TransformTangentToWorld(nTS,half3x3(i.tangentWS.xyz,bit,i.normalWS)));

                InputData id=(InputData)0;
                id.positionWS=i.positionWS; id.normalWS=nWS; id.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                id.shadowCoord=TransformWorldToShadowCoord(i.positionWS);
                #endif
                id.fogCoord=i.fog; id.vertexLighting=i.vertexLight;
                id.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.positionCS);
                id.bakedGI=SampleSH(nWS); id.shadowMask=half4(1,1,1,1);

                SurfaceData s=(SurfaceData)0;
                half cav=lerp(1,d.b*2,saturate(c.z));
                s.albedo=i.color.rgb*saturate(cav*.5+.5); s.metallic=c.x; s.smoothness=c.y*lerp(1,cav,.5); s.occlusion=1; s.alpha=1;
                s.normalTS=nTS; s.specular=0;
                if(k==0){ // skin: a touch more saturation and a warm scatter term in the shadowed/grazing areas
                    half l=dot(s.albedo,half3(.3,.59,.11));
                    s.albedo=max(0,lerp(l.xxx,s.albedo,1.2));
                    half wrap=saturate(dot(nWS,id.viewDirectionWS));
                    s.smoothness=min(s.smoothness,.29);
                    half key=saturate(dot(nWS,normalize(id.viewDirectionWS+half3(-.36,.55,.1))));
                    s.emission=s.albedo*(half3(.31,.235,.19)*(.18+.82*key)+half3(.15,.052,.037)*(1-wrap));
                } else if(k!=7) {
                    half rim=1-saturate(dot(nWS,id.viewDirectionWS));
                    s.emission=s.albedo*(.038+rim*rim*half3(.12,.18,.26));
                }
                if(k==7) s.emission=i.color.rgb*_Glow;
                half4 col=UniversalFragmentPBR(id,s);
                col.rgb=MixFog(clamp(col.rgb,0,2.0),id.fogCoord);
                return half4(col.rgb,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection; float3 _LightPosition;
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; };
            V vert(A i){
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 p=TransformObjectToWorld(i.positionOS.xyz); float3 n=TransformObjectToWorldNormal(i.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l=normalize(_LightPosition-p);
                #else
                float3 l=_LightDirection;
                #endif
                o.positionCS=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,n,l)));
                return o;
            }
            half4 frag(V i):SV_Target{ return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; };
            V vert(A i){ V o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS=TransformObjectToHClip(i.positionOS.xyz); return o; }
            half frag(V i):SV_Target{ return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; half3 normalWS:TEXCOORD0; };
            V vert(A i){ V o; UNITY_SETUP_INSTANCE_ID(i); o.positionCS=TransformObjectToHClip(i.positionOS.xyz); o.normalWS=TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag(V i):SV_Target{
                #if defined(_GBUFFER_NORMALS_OCT)
                float2 oct=PackNormalOctQuadEncode(normalize(i.normalWS));
                return half4(PackFloat2To888(saturate(oct*.5+.5)),0);
                #else
                return half4(normalize(i.normalWS),0);
                #endif
            }
            ENDHLSL
        }
    }
}
