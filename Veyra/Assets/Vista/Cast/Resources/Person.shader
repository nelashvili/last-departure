Shader "Veyra/Person" {
    Properties {
        _Complexion("Face detail",2D)="white"{}
        _Map("Albedo",2D)="white"{}
        _Pigment("Tint",Vector)=(1,1,1,1)
        _Cut("Cutout",Float)=0
        _Class("Surface",Float)=0
        _Gloss("Gloss",Float)=.3
        _Metal("Metal",Float)=0
        _PilotSkin("Warm lip correction",Float)=0
        _Projection("Projection",Float)=0
        _EyePose("Gaze",Vector)=(0,0,0,0)
        _Variation("Wardrobe",Vector)=(1,1,1,1)
    }
    SubShader {
        Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
        Pass {
            Tags {"LightMode"="UniversalForward"}
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Complexion); SAMPLER(sampler_Complexion);
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pigment,_Variation,_EyePose;
                float _Cut,_Class,_Gloss,_Metal,_Projection,_PilotSkin;
            CBUFFER_END
            float _CastTime;
            struct A {float3 positionOS:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0;float3 pigment:TEXCOORD1;float root:TEXCOORD2;float3 contour:TEXCOORD3;};
            struct V {float4 vertex:SV_POSITION;float3 pos:TEXCOORD0;half3 normal:TEXCOORD1;float2 uv:TEXCOORD2;float3 pigment:TEXCOORD3;float root:TEXCOORD4;float3 contour:TEXCOORD5;};
            V vert(A a){
                V v;v.pos=TransformObjectToWorld(a.positionOS);v.vertex=TransformWorldToHClip(v.pos);
                v.normal=TransformObjectToWorldNormal(a.normal);v.uv=a.uv;v.pigment=a.pigment;v.root=a.root;v.contour=a.contour;return v;
            }
            half4 frag(V v, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target{
                half4 tex=SAMPLE_TEXTURE2D(_Map,sampler_Map,v.uv);
                clip(tex.a-_Cut);
                half3 n=normalize(v.normal)*IS_FRONT_VFACE(side,1,-1);
                half3 view=GetWorldSpaceNormalizeViewDir(v.pos);
                half3 albedo=tex.rgb*_Pigment.rgb;
                if(_Class==0)albedo*=_Variation.rgb;
                if(_Class==1 && v.pigment.z>0){
                    half3 detail=SAMPLE_TEXTURE2D(_Complexion,sampler_Complexion,v.pigment.xy).rgb;
                    albedo=lerp(albedo,detail*1.32,.55*v.pigment.z);
                }
                bool skin=_Class==1 || _Class==6;
                if(_Class==6){
                    // Colour and fine relief stay in rest-pose UVs while the actual
                    // mouth, eyeballs and eyelids move independently of the atlas.
                    half3 detail=SAMPLE_TEXTURE2D(_Complexion,sampler_Complexion,v.pigment.xy).rgb;
                    half mask=saturate(v.pigment.z);
                    half height=log2(.025+dot(detail,half3(.3,.6,.1)));
                    float3 dx=ddx(v.pos),dy=ddy(v.pos);
                    float3 tx=cross(dy,n),ty=cross(n,dx);
                    float det=dot(dx,tx);
                    float3 grad=(tx*ddx(height)+ty*ddy(height))*sign(det)/max(abs(det),1e-9);
                    // Clamp the bump slope at silhouettes and retain fine relief on the cheeks.
                    float3 relief=grad*.000215*mask;
                    n=normalize(n-relief/max(1,length(relief)*2.65));
                    // Match the base skin around Talla's moving lips to the
                    // freckled cheek colour, retaining the original vermilion.
                    float2 fromLip=(v.pigment.xy*float2(1536,-1024)+float2(-1152,1024-765));
                    half surround=1-smoothstep(75,136,length(fromLip*float2(.87,1.48)));
                    half upper=smoothstep(18,48,-fromLip.y);
                    albedo*=lerp(half3(1.08,1.12,1.14),half3(.72,.56,.58),_PilotSkin*surround*(.31+.69*upper));
                    albedo=lerp(albedo,detail*1.06,.89*mask);
                    // Fine skin grain is anchored to the undistorted map.
                    float2 pore=v.pigment.xy*920;
                    float visible=1-smoothstep(.43,1.25,max(fwidth(pore).x,fwidth(pore).y));
                    float grain=frac(52.982*frac(dot(floor(pore),float2(.06711,.005837))));
                    albedo*=1+visible*mask*(grain-.5)*.105;
                }
                if(skin){
                    // Rest-space root shadow under the tapered hairline.
                    albedo*=1-v.contour.x*half3(.49,.54,.57);
                    float x=v.contour.y,y=v.contour.z;
                    half socket=(1-smoothstep(10,16,abs(x)))*(1-smoothstep(6,12,abs(y)));
                    half crease=1-smoothstep(0,1.35,abs(y-5.6+.021*x*x));
                    half rim=1-smoothstep(.1,1.15,abs(y+5.7-.013*x*x));
                    albedo*=1-socket*(crease*.23+rim*.19);
                    albedo+=half3(.027,.007,.005)*rim*socket;
                }
                if(skin && v.root>0){
                    // Soft contact shadow under the hairs, fading into bare skin.
                    albedo=lerp(albedo,albedo*.12+half3(.026,.024,.023),saturate(v.root));
                }
                if(_Class==5){
                    // Each tapered ribbon has a stable shade and root-to-tip coordinate.
                    half grey=smoothstep(.05,1.,v.uv.x);
                    albedo=lerp(half3(.028,.018,.013),half3(.20,.18,.16),grey)*lerp(.60,1.05,v.uv.y);
                    n=normalize(v.normal);
                }
                if(_Class==8){
                    // Tangent-space relief from the woven panel. Controls the
                    // response of stitching and hardware under the moving key.
                    half front=saturate(v.pigment.z);
                    half value=dot(tex.rgb,half3(.28,.61,.11));
                    float3 dx=ddx(v.pos),dy=ddy(v.pos);
                    float3 tx=cross(dy,n),ty=cross(n,dx);
                    float det=dot(dx,tx);
                    float3 grad=(tx*ddx(value)+ty*ddy(value))*sign(det)/max(1e-9,abs(det));
                    n=normalize(n-grad*.0012*front);
                    half3 lining=v.uv.x>.5?half3(.039,.048,.06):half3(.054,.036,.026);
                    albedo=lerp(lining*(.9+.18*value),tex.rgb*_Pigment.rgb*lerp(1,_Variation.rgb,.33)*1.26,front);
                }
                if(_Class==9){
                    n=normalize(v.normal);
                    albedo=lerp(half3(.021,.011,.008),half3(.108,.050,.026),v.uv.x);
                    albedo*=.62+.38*sin(v.uv.y*3.14159);
                }
                if(_Class==10){
                    // Continuous weave coordinates around each sleeve, carried
                    // in the bind pose so the pattern flexes with the elbow.
                    float along=v.pigment.x,angle=atan2(v.pigment.y,v.pigment.z);
                    float2 coords=float2(along*5+cos(angle)*.08,angle*2/3.14159);
                    float2 patch=abs(frac(coords*.5)*2-1);
                    half3 fabric=SAMPLE_TEXTURE2D(_Map,sampler_Map,(float2(1270,854)+patch*float2(47,34))/float2(1536,1024)).rgb;
                    half grain=saturate(dot(fabric,half3(.5,.7,.3))*3);
                    float folds=sin(along*161+sin(angle*3+along*24)*2.4)+.32*sin(along*370+cos(angle*5));
                    half wrinkle=(1-smoothstep(.01,.06,abs(along-.227)))+.3*smoothstep(.03,.085,along);
                    half seam=1-smoothstep(.001,.0026,abs(along-.059));
                    half tape=1-smoothstep(.010,.011,abs(along-.076));
                    half piping=1-smoothstep(.001,.002,abs(along-.084));
                    albedo=half3(.043,.044,.048)*_Pigment.rgb*(.34+grain*1.1)*(.91+.23*folds*wrinkle);
                    albedo=lerp(albedo,half3(.015,.016,.017),max(tape,seam));
                    albedo+=half3(.28,.185,.091)*piping*(.4+.6*grain);
                }
                if(_Class==11){
                    n=normalize(v.normal);
                    albedo=_Pigment.rgb*(.36+1.15*v.uv.x)*lerp(.65,1,v.uv.y);
                }
                if(_Class==12 || _Class==13){
                    n=normalize(v.normal);
                    albedo=_Pigment.rgb*(.39+.91*v.uv.x)*lerp(.91,.56,v.uv.y);
                }
                if(_Class==4)albedo+=half3(.033,.016,.009);
                if(_Class==3){
                    // Drive the base with luminance so the source blonde/brown
                    // tint does not override a character's selected hair colour.
                    half value=dot(tex.rgb,half3(.28,.59,.13));
                    float flow=v.uv.x+.0017*sin(38*v.uv.y+v.uv.x*57);
                    half fibre=sin(flow*1090)+.59*sin(flow*431+1.72)+.42*sin(flow*1733);
                    half resolved=1-smoothstep(.0007,.0045,fwidth(v.uv.x));
                    half strand=.89+.11*sin(flow*208.3+1.5*sin(v.uv.y*24));
                    albedo=_Pigment.rgb*(.083+.67*sqrt(value))*(1+.23*fibre*resolved)*strand;
                }
                float3 tangent=0;
                half lockValue=.5;
                if(_Class>=14){
                    float phase;
                    if(_Class==15){
                        // Every ribbon has a continuous material coordinate,
                        // including across the joints of the animated mesh.
                        n=normalize(v.normal);
                        float across=frac(v.uv.x);
                        lockValue=frac(floor(v.uv.x)*.618034+.21);
                        phase=across*28+lockValue*39+sin(v.uv.y*8+lockValue*9)*.68;
                        half bed=lerp(.71,1.01,smoothstep(.02,.29,v.uv.y));
                        half fullness=.83+.15*sin(across*3.14159);
                        albedo=_Pigment.rgb*(.63+.47*lockValue)*bed*fullness;
                    }else{
                        float3 p=v.pigment;
                        half value=dot(tex.rgb,half3(.28,.59,.13));
                        // Trace the sweep around the tie, switching to the
                        // fall of the hair below it. Ignore atlas tile axes.
                        if(v.contour.z>=0 && v.contour.z<.5){
                            float slope=(p.y-.046)+.005*sin(31*p.z+5*p.x);
                            phase=atan2(p.x,slope)*221+sin(p.z*71+9*p.y)*1.9;
                        }else if(v.contour.z<0){
                            float width=length(float2(p.x+.009,max(0,p.y-.026)));
                            phase=atan2(p.z+.068,width)*217+sin(p.y*41+8*p.x)*3;
                        }else phase=p.x*2700+sin(p.y*42)*2.8;
                        phase+=.76*sin(phase*.113)+1.29*cos(phase*.077+39*p.z);
                        n=normalize(v.normal);
                        n*=dot(n,view)<0?-1:1;
                        albedo=_Pigment.rgb*(.40+.64*sqrt(value));
                    }
                    float2 grad=float2(ddx(phase),ddy(phase));
                    float3 axis=ddx(v.pos)*grad.y-ddy(v.pos)*grad.x;
                    tangent=axis*rsqrt(max(dot(axis,axis),1e-15));
                    tangent*=tangent.y>0?-1:1;
                    float resolution=length(grad);
                    half coarse=.069*sin(.29*phase+sin(phase*.074))*(1-smoothstep(3,10,resolution));
                    half fine=.16*(sin(phase)+.47*sin(phase*1.85))*(1-smoothstep(1.25,3.7,resolution));
                    albedo*=1+(_Class==16?.43:1)*(coarse+fine);
                }
                float3 right=UNITY_MATRIX_V[0].xyz;
                float3 up=float3(0,1,0);
                half3 key=normalize(view*.62+up*.65-right*.98);
                half3 edge=normalize(-view*.59+right*.95+up*.69);
                half light=dot(n,key);
                half soft=skin?saturate((light+.43)/1.43):saturate((light+.26)/1.26);
                half rim=pow(saturate(dot(edge,n)),2);
                half ndv=saturate(dot(n,view));
                half3 fill=half3(.135,.169,.219)+.17*max(0,SampleSH(n));
                half3 lit=albedo*(fill+half3(.97,.805,.71)*soft+rim*half3(.65,.93,1.28));
                half highlight=pow(saturate(dot(normalize(key+view),n)),exp2(3+6*_Gloss));
                lit+=highlight*(_Class==2?0:skin?.026:.018+.23*_Metal)*half3(1,.87,.72);
                lit+=rim*half3(.096,.164,.24)*(.48+_Gloss);
                if(_Class==5){
                    lit+=.018*pow(saturate(dot(n,normalize(view+key))),9)*v.uv.y;
                }
                if(skin){
                    lit+=albedo*half3(.20,.087,.054)*(1-soft);
                    lit+=albedo*half3(.045,.055,.075)*saturate(dot(n,view));
                }
                if(_Class==8){
                    half polish=saturate((max(albedo.r,albedo.b)-.07)*2.2);
                    lit+=polish*.08*pow(saturate(dot(n,normalize(key+view))),30);
                    lit+=albedo*.075;
                }
                if(_Class==9){
                    half sheen=pow(saturate(dot(n,normalize(view+up*.44-right*.31))),19);
                    lit*=.82;
                    lit+=sheen*half3(.029,.021,.016)*(.4+v.uv.x);
                }
                if(_Class==11 || _Class==3 || _Class==13){
                    half gloss=pow(saturate(dot(n,normalize(view+up*.75-right*.24))),16);
                    half3 h=normalize(key+view);
                    half3 along=normalize(cross(n,normalize(cross(up+.16*right,n)+1e-4))+1e-4);
                    half ls=dot(along,h);
                    half satin=pow(saturate(1-ls*ls),32)*soft;
                    lit=lit*.8+(gloss*half3(.041,.034,.027)+satin*half3(.064,.051,.043))*(_Class==11?v.uv.x:.53);
                }
                if(_Class>=14){
                    half3 h=normalize(key+view);
                    half c=dot(tangent,h);
                    half shift=.12*(lockValue-.5);
                    half shine=pow(saturate(1-(c+.09+shift)*(c+.09+shift)),68);
                    half broad=pow(saturate(1-(c-.17)*(c-.17)),18);
                    half scatter=saturate(.17+soft*.83)*smoothstep(.035,.65,ndv);
                    lit=lit*.78+(_Class==15?1:.48)*scatter*(shine*half3(.037,.034,.031)*(.55+.55*lockValue)+broad*albedo*.24);
                }
                if(_Class==7){
                    // Diffuse bounce inside the mouth keeps the occluded lower
                    // incisors warm. Limit the hard shine on upper teeth.
                    half occlusion=smoothstep(.16,.94,ndv);
                    lit=(half3(.024,.017,.013)+min(.145,albedo*.78)*(.34+.59*soft))*(.46+.54*occlusion);
                }
                if(_Class==12)lit=albedo*(.55+.68*soft);
                if(_Class==2){
                    // Ocular coordinates in millimetres. The iris turns with
                    // the globe while the lid shadow stays under the socket.
                    float2 q=v.uv;
                    float r=length(q);
                    float feather=max(.20,.57*fwidth(r));
                    float theta=atan2(q.y,q.x);
                    float fibre=theta+.036*sin(4.3*r+theta*8)+.044*sin(theta*17);
                    float detail=1-smoothstep(.28,.92,feather);
                    half grain=.16*sin(37*fibre)+.12*sin(71*theta+.9*r)+.08*sin(113*theta);
                    half iris=1-smoothstep(5.63-feather,5.63+feather,r);
                    half ring=smoothstep(4.56,5.66,r);
                    half pupil=1-smoothstep(2.21-feather,2.21+feather,r);
                    half radial=1-smoothstep(.24,1.63,abs(r-3.88));
                    half3 stroma=_Pigment.rgb*(.79+.35*radial+grain*detail)*(1-.67*ring);
                    stroma+=half3(.043,.018,.004)*(1-smoothstep(2.2,3.55,r))*(.72+detail*grain);
                    stroma*=.76-.24*q.y/max(r,1.0);
                    stroma=lerp(stroma,half3(.0026,.0021,.002),pupil);
                    half outer=smoothstep(6.0,12.,r);
                    half3 sclera=lerp(half3(.345,.316,.29),half3(.176,.095,.074),outer);
                    half limb=1-smoothstep(.0,1.07,abs(r-5.57));
                    sclera*=1-.52*limb;
                    float2 socket=q+_EyePose.xy;
                    float lid=3.05-.022*socket.x*socket.x-6.7*_EyePose.z;
                    half shadow=lerp(.21,.96,smoothstep(.04,5.63,lid-socket.y));
                    half occlusion=(1-.43*smoothstep(5,12,abs(socket.x)))*lerp(.68,1.,smoothstep(-5.8,-3.1,socket.y));
                    lit=lerp(sclera,stroma,iris)*shadow*occlusion*(.44+.70*soft);
                    // Broad cool environment and a soft rectangular catchlight.
                    float3 refl=reflect(-view,n);
                    float2 glint=float2(dot(refl,right),dot(refl,up));
                    float2 window=abs(glint-float2(-.28,.31));
                    half reflection=1-smoothstep(.50,1.50,length(window/float2(.116,.071)));
                    half keyPt=pow(saturate(dot(n,normalize(view+up*.126-right*.143))),600);
                    half fillPt=pow(saturate(dot(n,normalize(view+up*.08+right*.251))),540);
                    half wet=1-smoothstep(.02,.54,abs(socket.y+4.47-.015*socket.x*socket.x));
                    lit+=half3(.78,.88,1.)*(.54*reflection+.48*keyPt+.15*fillPt+.038*wet+.019*saturate(glint.y))*smoothstep(-1,1.25,lid-socket.y);
                }
                if(_Projection>.5){
                    half3 hue=_Projection<1.5?half3(1,.46,.095):half3(.13,.66,1);
                    half bands=.88+.12*sin((v.pos.y*180-_CastTime*2.5)*6.2832);
                    half sweep=smoothstep(.95,1.,frac(v.pos.y*.54-_CastTime*.32));
                    half fade=saturate((v.pos.y-(_Projection<1.5?1.26:.89))*4);
                    clip(fade-.06);
                    half lum=dot(lit,half3(.27,.64,.09));
                    half signal=lum/(.36+lum);
                    lit=(.37*lit+hue*(.025+signal*.93+.13*pow(1-ndv,3)+.045*sweep))*lerp(1,bands,.70)*fade;
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
        Pass {
            Name "DepthOnly"
            Tags {"LightMode"="DepthOnly"}
            ZWrite On ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pigment,_Variation,_EyePose;
                float _Cut,_Class,_Gloss,_Metal,_Projection,_PilotSkin;
            CBUFFER_END
            struct A {float3 positionOS:POSITION; float2 uv:TEXCOORD0;};
            struct V {float4 vertex:SV_POSITION; float2 uv:TEXCOORD0;float y:TEXCOORD1;};
            V vert(A a){
                V v;float3 p=TransformObjectToWorld(a.positionOS);
                v.vertex=TransformWorldToHClip(p);v.uv=a.uv;v.y=p.y;return v;
            }
            half4 frag(V v):SV_Target{
                clip(SAMPLE_TEXTURE2D(_Map,sampler_Map,v.uv).a-_Cut);
                if(_Projection>.5)clip(v.y-(_Projection<1.5?1.275:.905));
                return 0;
            }
            ENDHLSL
        }
        Pass {
            Name "DepthNormals"
            Tags {"LightMode"="DepthNormals"}
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Map); SAMPLER(sampler_Map);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pigment,_Variation,_EyePose;
                float _Cut,_Class,_Gloss,_Metal,_Projection,_PilotSkin;
            CBUFFER_END
            struct A {float3 positionOS:POSITION;float3 normal:NORMAL; float2 uv:TEXCOORD0;};
            struct V {float4 vertex:SV_POSITION; float2 uv:TEXCOORD0;float y:TEXCOORD1;float3 normal:TEXCOORD2;};
            V vert(A a){
                V v;float3 p=TransformObjectToWorld(a.positionOS);
                v.vertex=TransformWorldToHClip(p);v.uv=a.uv;v.y=p.y;v.normal=TransformObjectToWorldNormal(a.normal);return v;
            }
            half4 frag(V v):SV_Target{
                clip(SAMPLE_TEXTURE2D(_Map,sampler_Map,v.uv).a-_Cut);
                if(_Projection>.5)clip(v.y-(_Projection<1.5?1.275:.905));
                return half4(normalize(v.normal),0);
            }
            ENDHLSL
        }
    }
}
