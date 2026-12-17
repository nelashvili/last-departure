Shader "Veyra/Twilight" {
SubShader { Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
Cull Off ZWrite Off
Pass {
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
struct v2f {float4 pos:SV_POSITION;float3 d:TEXCOORD0;};
v2f vert(float4 p:POSITION){v2f o;o.pos=TransformObjectToHClip(p.xyz);o.d=p.xyz;return o;}
float hash(float2 p){float3 t=frac(float3(p.xyx)*float3(.1031,.1030,.0973));t+=dot(t,t.yzx+33.33);return frac((t.x+t.y)*t.z);}
float n(float2 p){float2 f=frac(p),i=floor(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
float4 frag(v2f i):SV_Target {
float3 d=normalize(i.d);
float2 uv=float2(atan2(d.x,d.z),asin(d.y));
float2 q=uv*355;
float3 col=float3(.002,.006,.014)+float3(.018,.04,.095)*n(uv*6)+step(.996,hash(floor(q)))*(1-smoothstep(.02,.36,length(frac(q)-.5)))*1.9;
float3 axis=normalize(float3(-.58,-.94,1));
float r=length(d-axis)/.867;
float3 halo=float3(.28,.63,1.1);
col+=halo*(.28*exp(-abs(1-r)*10)+1.7*exp(-abs(1-r)*92));
if(r<1){
float h=sqrt(1-r*r);
float2 p=float2(d.x+.25*d.y,d.y-d.x*.15+h*.28);
float clouds=0,weight=.52;
for(int k=0;k<6;k++){clouds+=weight*n(p*float2(12,42));p=p*2.03+6.3;weight*=.52;}
col=lerp(float3(.015,.042,.08),float3(.53,.72,.83),smoothstep(.26,.83,clouds))*saturate(.74-d.x*1.65);
col+=halo*pow(r,18)+1.6*pow(r,130);}
float light=saturate(dot(d,normalize(float3(-.43,.24,1))));
col+=float3(1,.61,.28)*(.28*pow(light,50)+3.5*pow(light,900)+14*pow(light,15000));
return float4(col,1);
}
ENDHLSL
}
}}
