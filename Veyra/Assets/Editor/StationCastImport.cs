using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using System.Collections.Generic;

public sealed class StationMaps : AssetPostprocessor {
    void OnPreprocessTexture(){
        if(assetPath.StartsWith("Assets/Vista/Cast/Surfaces/") && char.IsUpper(Path.GetFileName(assetPath)[0])){
            var face=(TextureImporter)assetImporter;
            face.npotScale=TextureImporterNPOTScale.None;
            face.maxTextureSize=2048;
            face.textureCompression=TextureImporterCompression.Uncompressed;
            face.mipmapEnabled=true;
            face.anisoLevel=4;
            return;
        }
        if(!assetPath.StartsWith("Assets/Vista/Cast/Surfaces/"))return;
        var map=(TextureImporter)assetImporter;
        map.sRGBTexture=true;
        map.alphaIsTransparency=true;
        map.anisoLevel=4;
        map.maxTextureSize=assetPath.EndsWith(".jpg")?2048:1024;
        map.mipmapEnabled=true;
    }
}

// Editor-only bake. The player needs no external GLB loader or data files.
public static class StationCastImport {
    const string Target="Assets/Vista/Cast/Resources/People";
    public static void BakeBatch(){
        AssetDatabase.Refresh();
        BakeSelected(File.ReadAllLines("../.engine/humans/batch.txt"));
    }
    [Serializable] sealed class Look {
        public string face, hairColor, hair;
        public float[] marks, tint, iris, edge;
        public bool minor;
    }
    public static void BakeBeards()=>BakeSelected("ivo","ref1");
    public static void BakeLeads()=>BakeSelected("ivo","talla");
    static void BakeSelected(params string[] ids){
        Directory.CreateDirectory(Target);
        foreach(string id in ids){
            using(var reader=new BinaryReader(File.OpenRead("../.engine/humans/packed/"+id+".rig")))BakeActor(reader,id);
        }
        AssetDatabase.SaveAssets();
    }
    public static void Bake(){
        Directory.CreateDirectory(Target);
        AssetDatabase.Refresh();
        foreach(var file in Directory.GetFiles("../.engine/humans/packed","*.rig")){
            using(var reader=new BinaryReader(File.OpenRead(file)))BakeActor(reader,Path.GetFileNameWithoutExtension(file));
        }
        AssetDatabase.SaveAssets();
    }
    // Bake a second UV set for complexion detail. The underlying animation and
    // silhouette are entirely skeletal, including eyelids and moving lips.
    static void Complexion(Mesh mesh,Transform[] bones,Look look){
        var m=look.marks;
        var eye=Array.Find(bones,b=>b.name=="LeftEye").position;
        float width=Mathf.Abs(eye.x),lip=m[6]*.001f,nose=m[5]*.001f;
        var uv=new List<Vector3>(mesh.vertexCount);
        float Fade(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        foreach(var v in mesh.vertices){
            float x=Mathf.Abs(v.x),y=eye.y-v.y;
            float d=Mathf.Max(0,x-width);
            float u=m[0]-v.x*(m[2]/width)*(1-65*d*d);
            float t=y<0 ? m[1]+y*m[2]/width
                : y<nose ? Mathf.Lerp(m[1],m[3],y/nose)
                : y<lip ? Mathf.Lerp(m[3],m[4],(y-nose)/(lip-nose))
                : m[4]+(y-lip)*m[2]/width;
            float mask=Fade(x,.064f,.047f)*Fade(y,-.065f,-.037f)
                *Fade(y,lip+.037f,lip+.013f)*Fade(v.z-eye.z,-.022f,.007f);
            float socket=new Vector2(x-width,y*2.35f).magnitude;
            mask*=Fade(socket,.0148f,.0205f);
            mask*=Fade(new Vector2(x,(y-lip)*2.6f).magnitude,.024f,.034f);
            mask*=Mathf.Lerp(.2f,1,Fade(new Vector2(x,(y-nose)*1.8f).magnitude,.012f,.021f));
            // Preserve Mira's original features. Only transfer light freckles.
            if(look.minor)mask*=.38f*Fade(y,.006f,.021f)*Fade(y,.048f,.026f)*Fade(x,.012f,.024f);
            uv.Add(new Vector3(u/m[7],1-t/m[8],mask));
        }
        mesh.SetUVs(1,uv);
        // Eye and hair contact masks remain fixed in skin space.
        var contours=new List<Vector3>(mesh.vertexCount);
        foreach(var v in mesh.vertices){
            var p=(v-new Vector3(0,eye.y,eye.z))*1000;
            float a=Mathf.Atan2(-p.x,p.y)*Mathf.Rad2Deg+103;
            float shade=0;
            if(look.edge!=null && a>=0 && a<look.edge.Length-1 && p.z>-46){
                int i=(int)a;
                float r=Mathf.Lerp(look.edge[i],look.edge[i+1],a-i);
                if(look.edge[i]>0 && look.edge[i+1]>0){
                    float dist=r-new Vector2(p.x,p.y).magnitude;
                    shade=Fade(dist,7,-.8f)*Fade(dist,-14,-3);
                }
            }
            contours.Add(new Vector3(shade,Mathf.Abs(p.x)-width*1000,p.y));
        }
        mesh.SetUVs(3,contours);
    }
    // Five rigid spans with interpolated skin weights. Drivers are siblings
    // so the solver can set their world poses without accumulating roll.
    static void BindLengths(string style,HashSet<int> scalp,Mesh mesh,Vector3 eye,Transform head,
            ref Transform[] bones,ref Matrix4x4[] bind,BoneWeight[] weights){
        bool bob=style=="toigo_inverted_bob",pony=style=="ponytail01";
        var vertices=mesh.vertices;
        float depth=0;
        foreach(int v in scalp)if(vertices[v].y>eye.y-.061f)depth=Mathf.Max(depth,eye.z-vertices[v].z);
        float size=pony?Mathf.Clamp(depth/.231f,.81f,1.08f):1;
        const int spans=5;
        int count=bob?5:1,first=bones.Length,skull=Array.IndexOf(bones,head);
        float start=bob?.034f:pony?.043f*size:-.082f;
        float step=bob?.042f:pony?.060f*size:.078f;
        Array.Resize(ref bones,first+count*spans);
        Array.Resize(ref bind,bones.Length);
        for(int c=0;c<count;c++){
            for(int i=0;i<=spans;i++){
                int index=first+c*spans+i;
                var joint=new GameObject(index==first?"HairGuide0":"Length_"+c+"_"+i).transform;
                joint.SetParent(head,false);
                float u=i/(float)spans;
                Vector3 offset;
                if(bob){
                    float sign=c<2?-1:1;
                    offset=c==2?new Vector3(0,0,-.154f):
                        c==1||c==3?new Vector3(sign*.083f,0,-.072f):
                        new Vector3(sign*(.067f-.021f*u),0,-.007f+.024f*u);
                }else if(pony)offset=new Vector3(0,0,(-.166f-.031f*Mathf.Min(1,u*3)-.04f*Mathf.SmoothStep(0,1,u))*size);
                else offset=new Vector3(0,0,-.176f-.079f*Mathf.Min(1,u*4)+.053f*Mathf.SmoothStep(0,1,u));
                offset.y=start-step*i;
                joint.position=eye+offset;
                if(i==spans){
                    if(!bob && !pony)joint.name="BraidEnd";
                    continue;
                }
                bones[index]=joint;bind[index]=joint.worldToLocalMatrix;
            }
        }
        float Fade(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        var coords=new List<Vector3>();
        mesh.GetUVs(3,coords);
        var rest=new List<Vector3>();
        mesh.GetUVs(1,rest);
        foreach(int v in scalp){
            Vector3 d=vertices[v]-eye;
            float fall=(start-d.y)/step;
            float u=Mathf.Clamp(fall-.5f,0,spans-1);
            int j=Mathf.Min((int)u,spans-2);
            float b=u-j;
            float tail=pony?Fade(-d.z/size,.144f,.17f)*Fade(-d.y/size,-.044f,-.004f):0;
            // Carry eye-relative rest coordinates to the colour pass.
            rest[v]=d/size;
            coords[v]=new Vector3(d.x,d.y-(pony?.045f*size:0),pony?tail:-1);
            if(!bob){
                float free=pony?tail:Fade(fall,0,.75f)*Fade(-d.z,.10f,.145f);
                weights[v]=new BoneWeight{boneIndex0=skull,weight0=1-free,
                    boneIndex1=first+j,weight1=free*(1-b),boneIndex2=first+j+1,weight2=free*b};
            }else{
                float angle=Mathf.Atan2(d.x,d.z+.068f);
                float blend=Mathf.Clamp((Mathf.Abs(angle)-.61f)/1.06f,0,2);
                int a=Mathf.Min(1,(int)blend);
                float side=Fade(blend-a,0,1);
                int l=first+(angle<0?a:4-a)*spans+j,r=l+(angle<0?spans:-spans);
                if(fall<.5f){
                    float free=Fade(fall,-.3f,.5f);
                    weights[v]=new BoneWeight{boneIndex0=skull,weight0=1-free,
                        boneIndex1=l,weight1=(1-side)*free,boneIndex2=r,weight2=side*free};
                }else weights[v]=new BoneWeight{boneIndex0=l,weight0=(1-b)*(1-side),
                    boneIndex1=l+1,weight1=b*(1-side),boneIndex2=r,weight2=(1-b)*side,
                    boneIndex3=r+1,weight3=b*side};
            }
        }
        mesh.SetUVs(3,coords);
        mesh.SetUVs(1,rest);
    }
    static bool Flowing(string style)=>style=="ponytail01" || style=="toigo_inverted_bob" || style=="braid01";
    // Hair guides are children of the head. Their rest matrices preserve the
    // original mesh. The underlying cut and its finer ribbons move together.
    static void BindHair(string style,HashSet<int> scalp,Mesh mesh,ref Transform[] bones,ref Matrix4x4[] bind,BoneWeight[] weights){
        if(scalp.Count==0)return;
        var head=Array.Find(bones,b=>b.name=="Head");
        var eye=Array.Find(bones,b=>b.name=="LeftEye").position;eye.x=0;
        if(Flowing(style)){
            BindLengths(style,scalp,mesh,eye,head,ref bones,ref bind,weights);
            return;
        }
        bool crop=style.StartsWith("short") || style=="afro01";
        int first=bones.Length;
        Array.Resize(ref bones,first+3);Array.Resize(ref bind,first+3);
        for(int i=0;i<3;i++){
            var guide=new GameObject("HairGuide"+i).transform;
            guide.SetParent(head,false);
            var offset=i==2 ? new Vector3(0,.055f,-.103f)
                :new Vector3((i==0?-1:1)*.054f,.051f,-.032f);
            guide.position=eye+offset;
            bones[first+i]=guide;
            bind[first+i]=guide.worldToLocalMatrix;
        }
        int baseId=Array.IndexOf(bones,head);
        var vertices=mesh.vertices;
        float Fade(float value,float lo,float hi)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,value));
        foreach(int v in scalp){
            Vector3 d=vertices[v]-eye;
            float tail=Fade(-d.z,.083f,.147f);
            float side=Fade(d.x,-.027f,.027f);
            float free=(crop?.039f:.095f)*Fade(-d.y,-.089f,.036f);
            // The roots stay welded to the skull. The outermost layer
            // carries progressively more of each guide's angular motion.
            weights[v]=new BoneWeight{boneIndex0=baseId,weight0=1-free,
                boneIndex1=first,weight1=free*(1-tail)*(1-side),
                boneIndex2=first+1,weight2=free*(1-tail)*side,
                boneIndex3=first+2,weight3=free*tail};
        }
    }
    static void BakeActor(BinaryReader r,string id){
        var look=JsonUtility.FromJson<Look>(File.ReadAllText("../.engine/humans/packed/"+id+".look.json"));
        if(!ColorUtility.TryParseHtmlString("#"+look.hairColor,out Color strand))throw new InvalidDataException(id);
        int Count()=>r.ReadInt32();
        string Text()=>System.Text.Encoding.UTF8.GetString(r.ReadBytes(Count()));
        float F()=>r.ReadSingle();
        Vector3 V()=>new Vector3(F(),F(),F());
        Vector3[] Vectors(int n){
            var array=new Vector3[n];
            for(int i=0;i<n;i++)array[i]=V();
            return array;
        }
        var root=new GameObject(id);
        var skinned=root.AddComponent<SkinnedMeshRenderer>();
        var bones=new Transform[Count()];
        var arms=new List<Transform>();
        var bind=new Matrix4x4[bones.Length];
        for(int i=0;i<bones.Length;i++){
            var bone=bones[i]=new GameObject(Text()).transform;
            int parent=Count();
            bone.SetParent(parent<0?root.transform:bones[parent],false);
            bone.position=V();
            // Store arm bind axes pointing down the sleeve, so relaxed arms
            // are identity in the same pose space as the chapter's gestures.
            if(bone.name=="LeftArm"||bone.name=="RightArm"){
                bone.localRotation=Quaternion.Euler(0,0,bone.name=="LeftArm"?-90:90);
                arms.Add(bone);
            }
            bind[i]=bone.worldToLocalMatrix;
        }
        foreach(var arm in arms)arm.localRotation=Quaternion.identity;
        int n=Count();
        var mesh=new Mesh{name=id+" skin",indexFormat=IndexFormat.UInt32};
        mesh.vertices=Vectors(n);mesh.normals=Vectors(n);
        var uv=new Vector2[n];
        for(int i=0;i<n;i++)uv[i]=new Vector2(F(),F());
        mesh.uv=uv;Complexion(mesh,bones,look);
        var weights=new BoneWeight[n];
        for(int i=0;i<n;i++)weights[i]=new BoneWeight{boneIndex0=r.ReadUInt16(),boneIndex1=r.ReadUInt16(),boneIndex2=r.ReadUInt16(),boneIndex3=r.ReadUInt16()};
        for(int i=0;i<n;i++){
            weights[i].weight0=F();weights[i].weight1=F();weights[i].weight2=F();weights[i].weight3=F();
        }
        var scalp=new HashSet<int>();
        var mats=new Material[Count()];
        mesh.subMeshCount=mats.Length;
        var shader=Shader.Find("Veyra/Person");
        if(!shader)throw new Exception("Missing Veyra/Person");
        for(int i=0;i<mats.Length;i++){
            string name=Text(),src=Text();
            var mat=mats[i]=new Material(shader){name=id+" "+i+" "+name};
            if(src!=""){
                var albedo=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vista/Cast/Surfaces/"+src);
                if(!albedo)throw new InvalidDataException(src);
                mat.SetTexture("_Map",albedo);
            }
            var tint=new Vector4(F(),F(),F(),F());
            float metallic=F(),rough=F(),alpha=F();
            bool skin=name=="Skin",hair=name=="Hair",eye=name=="Eyes";
            if(hair || name=="Locks"){
                tint=strand.linear;
                if(hair)tint*=1.52f;
            }
            if(skin){
                var detail=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vista/Cast/Surfaces/"+look.face+".png");
                if(!detail)throw new InvalidDataException(look.face);
                mat.SetTexture("_Complexion",detail);
                mat.SetFloat("_PilotSkin",id=="talla"?1:0);
            }
            if(name=="Teeth")tint=new Vector4(.19f,.16f,.14f,1);
            if(eye)tint=new Vector4(look.iris[0],look.iris[1],look.iris[2],1);
            if(name=="Roots")tint=strand.linear;
            if(name=="Lashes")tint=Color.Lerp(new Color(.022f,.011f,.006f),strand.linear,.081f);
            if(name=="Eyebrows")tint=new Vector4(.46f,.41f,.34f,1);
            mat.SetVector("_Pigment",tint);
            mat.SetFloat("_Cut",hair?.34f:name=="Eyelashes"?.62f:name=="Eyebrows"?.46f:alpha);
            mat.SetFloat("_Class",name=="Whiskers"?5:skin?6:name=="Teeth"?7:eye?2:hair||name=="Beard"?3:name=="Eyebrows"||name=="Eyelashes"?4:0);
            if(name=="Sleeves"){
                mat.SetFloat("_Class",10);
                mat.SetTexture("_Map",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Vista/Cast/Surfaces/Workwear.png"));
                mat.SetVector("_Pigment",id=="talla"?new Vector4(.9f,1,1.2f,1):new Vector4(.88f,.80f,.74f,1));
                mat.SetFloat("_Cut",0);
            }
            if(name=="Workwear"){
                mat.SetFloat("_Class",8);
                mat.SetVector("_Pigment",new Vector4(look.tint[0],look.tint[1],look.tint[2],1));
            }
            if(name=="Lashes")mat.SetFloat("_Class",12);
            if(name=="Roots")mat.SetFloat("_Class",13);
            if(name=="Locks")mat.SetFloat("_Class",11);
            if(name=="Wisps")mat.SetFloat("_Class",9);
            if(hair && Flowing(look.hair)){
                mat.SetFloat("_Class",look.hair=="braid01"?16:14);
                mat.SetVector("_Pigment",strand.linear);
            }
            if(name=="Tresses"){
                mat.SetFloat("_Class",15);
                mat.SetVector("_Pigment",strand.linear);
            }
            mat.SetFloat("_Gloss",eye?.85f:skin?.36f:Mathf.Clamp(1-rough,.13f,.64f));
            mat.SetFloat("_Metal",metallic);
            mat.SetFloat("_Projection",id=="sava"?1:id=="ryn"?2:0);
            var idx=new int[Count()];
            Buffer.BlockCopy(r.ReadBytes(idx.Length*4),0,idx,0,idx.Length*4);
            mesh.SetTriangles(idx,i,false);
            if(hair || name=="Tresses" || name=="Locks" || name=="Wisps" || name=="Roots")scalp.UnionWith(idx);
            if(mat.GetFloat("_Class")==10){
                var cloth=new List<Vector3>();
                mesh.GetUVs(1,cloth);
                var arm=Array.Find(bones,b=>b.name=="LeftArm").position;
                var points=mesh.vertices;
                foreach(int v in idx){
                    var pos=points[v];
                    cloth[v]=new Vector3(Mathf.Abs(pos.x)-Mathf.Abs(arm.x),pos.y-arm.y,pos.z-arm.z);
                }
                mesh.SetUVs(1,cloth);
            }
            if(name=="Workwear"){
                // UV1.z is free outside the complexion layer.
                var mask=new List<Vector3>();
                mesh.GetUVs(1,mask);
                int start=Count(),count=Count();
                for(int v=start;v<start+count;v++)mask[v]=new Vector3(0,0,F());
                mesh.SetUVs(1,mask);
            }
            if(name=="Whiskers"){
                var shadow=new Vector2[n];
                for(int v=0;v<n;v++)shadow[v].x=F();
                mesh.uv3=shadow;
            }
        }
        BindHair(look.hair,scalp,mesh,ref bones,ref bind,weights);
        mesh.boneWeights=weights;mesh.bindposes=bind;
        int shapes=Count();
        for(int k=0;k<shapes;k++){
            var shape=Text();
            var keys=new int[Count()];
            for(int i=0;i<keys.Length;i++)keys[i]=Count();
            var offsets=new Vector3[n];
            foreach(int j in keys)offsets[j]=V();
            mesh.AddBlendShapeFrame(shape,100,offsets,null,null);
        }
        mesh.RecalculateBounds();
        skinned.sharedMesh=mesh;skinned.sharedMaterials=mats;skinned.bones=bones;
        skinned.rootBone=bones[0];skinned.quality=SkinQuality.Bone4;
        skinned.localBounds=new Bounds(Vector3.zero,new Vector3(1.9f,2.6f,1.9f));
        skinned.shadowCastingMode=ShadowCastingMode.Off;
        string prefix=Target+"/"+id;
        AssetDatabase.CreateAsset(mesh,prefix+".asset");
        foreach(var mat in mats)AssetDatabase.AddObjectToAsset(mat,mesh);
        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(root,prefix+".prefab");
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log("Baked "+id+" "+n+" vertices, "+shapes+" facial shapes");
    }
}
