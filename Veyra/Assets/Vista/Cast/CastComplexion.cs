using UnityEngine;

// Sample the portrait once when building a hero's mesh. Bake skin tone, brow,
// beard and cheek variation into vertex colour. Eyes and lips animate separately.
static class CastComplexion {
    // Atlas pixel coordinates at the eye line, then half pupil spacing and lip height.
    struct Mapping {
        public float x,y,span,mouth;
        public Mapping(float x,float y,float span,float mouth){
            this.x=x;this.y=y;this.span=span;this.mouth=mouth;
        }
    }
    static Mapping Landmarks(string id){
        switch(id){
            case "sava": return new Mapping(281,189,50,295);
            case "ryn": return new Mapping(779,190,51,293);
            case "talla": return new Mapping(1295,183,48,290);
            case "ivo": return new Mapping(266,695,49,802);
            case "officer":return new Mapping(769,689,57,810);
            case "courier":return new Mapping(1298,676,54,802);
            default:return default;
        }
    }
    static Texture2D atlas;
    public static Color Tint(Persona person,Vector3 d,Color skin){
        if(!person.hero || d.z<.34f)return skin;
        var map=Landmarks(person.id);
        if(map.span==0)return skin;
        if(!atlas)atlas=Resources.Load<Texture2D>("Portraits");
        if(!atlas || !atlas.isReadable)return skin;
        float u=map.x-d.x*map.span/.297f;
        float v=map.y+(.04f-d.y)*(map.mouth-map.y)/.655f;
        Color c=atlas.GetPixelBilinear(u/1536,1-v/1024);
        float blend=Mathf.SmoothStep(0,1,(d.z-.34f)/.33f)
                   *Mathf.SmoothStep(0,1,(.74f-Mathf.Abs(d.x))/.18f)
                   *Mathf.SmoothStep(0,1,(.56f-d.y)/.21f)
                   *Mathf.SmoothStep(0,1,(d.y+1f)/.15f);
        // Compensate for the portrait's directional lighting, retaining warm and cool tones.
        return Color.Lerp(skin,c*1.12f,.56f*blend);
    }
}
