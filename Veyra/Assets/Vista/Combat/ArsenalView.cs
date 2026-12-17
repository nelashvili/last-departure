using UnityEngine;

// Read-only view of the Arsenal's viewmodel state for ViewmodelPolish (animation layers, moving parts, heat glow).
// Internal only: the public Arsenal API and its behaviour are unchanged.
public sealed partial class Arsenal {
    internal Transform ViewModel(int i)=>models[i];
    internal int ViewShown=>(int)shown;
    internal float ViewLower=>lower;
    internal float ViewAds=>Mathf.SmoothStep(0,1,adsT);
    internal float ViewVentPose=>ventPose;
    internal float ViewKick=>vmKick;
    internal float ViewLastShot=>lastShot;
    internal float ViewSpeed=>speed;
    internal float ViewHeat(int i)=>heat[i];
    internal bool ViewVenting(int i)=>venting[i];
    internal int ViewShots;   // shots fired, counted by Shoot() for the playtest bot
}
