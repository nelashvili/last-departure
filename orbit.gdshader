shader_type sky;
float hash(vec2 p){
	return fract(sin(dot(p,vec2(41.37,289.71)))*43758.54);
}
float noise(vec2 p){
	vec2 f=fract(p); f=f*f*(3.-2.*f); vec2 i=floor(p);
	return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1)),f.x),f.y);
}
void sky(){
	vec3 d=EYEDIR;
	vec2 p=vec2(atan(d.x,-d.z),asin(d.y));
	vec2 q=p*470.;
	float star=step(.996,hash(floor(q)))*(1.-smoothstep(.0,.42,length(fract(q)-.5)));
	vec3 col=vec3(.004,.011,.032)+vec3(.015,.05,.11)*noise(p*6.)+star*1.8;
	vec3 axis=normalize(vec3(.22,-.29,-1.));
	float r=length(d-axis)/.48;
	col+=vec3(.12,.51,1.)*exp(-abs(r-1.)*21.);
	if(r<1.){
		float z=sqrt(1.-r*r);
		vec2 uv=vec2(d.x+.23*d.y,d.y+z*.16);
		float n=0.; float a=.56;
		for(int i=0;i<6;i++){ n+=a*noise(uv*vec2(13.,36.)); uv=uv*2.08+4.; a*=.53; }
		col=mix(vec3(.012,.046,.12),vec3(.29,.56,.77),smoothstep(.31,.83,n));
		col*=.26+1.4*clamp(.4-d.x+.6*d.y,0.,1.);
		col+=vec3(.32,.83,1.4)*pow(r,14.)+vec3(1.4)*pow(r,120.);
	}
	COLOR=col;
}
