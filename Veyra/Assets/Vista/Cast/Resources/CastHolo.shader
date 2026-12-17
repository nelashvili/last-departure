// Holographic projection for the cast (Sava, Ryn) and frosted glass (pod lid).
// Additive by default: fresnel rim, world-space scanlines, flicker, glitch bands and a fade window in world Y.
// Vertex colour luminance modulates the body so clothing and features still read through the glow.
Shader "Cast/Holo"
{
    Properties
    {
        _Color("Colour", Color) = (1,.55,.15,1)
        _Rim("Rim power", Float) = 2.2
        _Lines("Scanlines per metre", Float) = 140
        _Flicker("Flicker", Range(0,1)) = .25
        _FadeLo("Fade bottom (world y)", Float) = -100
        _FadeHi("Fade top (world y)", Float) = -99
        _Glitch("Glitch", Range(0,1)) = .3
        _Body("Body fill", Range(0,2)) = .6
        [Enum(UnityEngine.Rendering.BlendMode)] _Src("Src", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst("Dst", Float) = 10
        _Frost("Frost mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        // depth-only prepass (skipped for frost) so a hologram shows only its front surface, not its insides
        Pass
        {
            Name "HoloDepth"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite On ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Rim,_Lines,_Flicker,_FadeLo,_FadeHi,_Glitch,_Body,_Src,_Dst,_Frost;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; };
            struct V { float4 positionCS:SV_POSITION; };
            V vert(A i){ V o; o.positionCS=TransformObjectToHClip(i.positionOS.xyz); if(_Frost>.5) o.positionCS=float4(0,0,-2,1); return o; }
            half4 frag(V i):SV_Target{ return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Holo"
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst]
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color; half _Rim,_Lines,_Flicker,_FadeLo,_FadeHi,_Glitch,_Body,_Src,_Dst,_Frost;
            CBUFFER_END
            struct A { float4 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:TEXCOORD2; half fog:TEXCOORD3; };
            float _CastTime;
            float hash(float n){ return frac(sin(n)*43758.5453); }
            V vert(A i){
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 p=TransformObjectToWorld(i.positionOS.xyz);
                o.positionWS=p; o.positionCS=TransformWorldToHClip(p);
                o.normalWS=TransformObjectToWorldNormal(i.normalOS);
                o.color=i.color; o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(V i):SV_Target{
                float3 view=normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 n=normalize(i.normalWS);
                half nv=saturate(abs(dot(n,view)));
                half rim=pow(1-nv,_Rim);
                half lum=dot(SRGBToLinear(i.color.rgb),half3(.3,.59,.11));
                half emissive=step(.9,i.color.a);
                float t=_CastTime;
                if(_Frost>.5){
                    // frosted glass: milky, brighter at grazing angles, faint vertical streaks
                    half streak=.85+.15*sin(i.positionWS.x*90+sin(i.positionWS.y*13)*2);
                    half a=saturate((.08+rim*.4)*streak);
                    return half4(_Color.rgb*(.55+rim*.6)*a,a*_Color.a);
                }
                half lines=.86+.14*sin((i.positionWS.y*_Lines-t*3.0)*6.2831);
                half sweep=smoothstep(.0,.03,frac(i.positionWS.y*.9-t*.35))*.5+.75;
                half flick=1-_Flicker*step(.93,hash(floor(t*24)))*.6-_Flicker*.1*sin(t*53);
                half fade=saturate((i.positionWS.y-_FadeLo)/max(_FadeHi-_FadeLo,1e-3));
                float gb=floor(i.positionWS.y*22+floor(t*7)*3.1);
                half glitch=1+step(.955,hash(gb+floor(t*9)))*_Glitch*2.5;
                half form=.22+.78*saturate(dot(n,normalize(float3(.25,.85,.45))));
                half body=_Body*(.06+1.38*saturate(lum*1.4))*form+rim*.16+emissive*.6;
                half3 c=_Color.rgb*body*lines*sweep*flick*fade*glitch;
                return half4(c,saturate((.86+rim*.11)*fade*_Color.a));
            }
            ENDHLSL
        }
    }
}
