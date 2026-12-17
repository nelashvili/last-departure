// Staging only (never delivered): cut shader variants for fast capture builds.
using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

class StageStrip : IPreprocessShaders {
    public int callbackOrder => 100;
    static readonly HashSet<string> keep = new HashSet<string> {
        "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit" };
    static readonly string[] drop = { "_LIGHT_LAYERS", "_LIGHT_COOKIES", "LOD_FADE_CROSSFADE", "_DBUFFER_MRT1", "_DBUFFER_MRT2", "_DBUFFER_MRT3",
        "_WRITE_RENDERING_LAYERS", "_DETAIL_MULX2", "_DETAIL_SCALED", "_CLEARCOAT", "_CLEARCOATMAP", "_PARALLAXMAP", "_SPECULAR_SETUP",
        "EDITOR_VISUALIZATION", "DEBUG_DISPLAY", "LIGHTMAP_ON", "DYNAMICLIGHTMAP_ON", "DIRLIGHTMAP_COMBINED", "LIGHTMAP_SHADOW_MIXING",
        "SHADOWS_SHADOWMASK", "_MIXED_LIGHTING_SUBTRACTIVE", "_LIGHT_COOKIES", "PROBE_VOLUMES_L1", "PROBE_VOLUMES_L2", "_MAIN_LIGHT_SHADOWS_CASCADE",
        "_MAIN_LIGHT_SHADOWS_SCREEN", "USE_LEGACY_LIGHTMAPS", "LIGHTMAP_BICUBIC_SAMPLING", "_ALPHAMODULATE_ON",
        "INSTANCING_ON", "DOTS_INSTANCING_ON", "_SPOT", "STEREO_INSTANCING_ON", "STEREO_MULTIVIEW_ON", "_RECEIVE_SHADOWS_OFF",
        "_SPECULARHIGHLIGHTS_OFF", "_ENVIRONMENTREFLECTIONS_OFF", "_OCCLUSIONMAP", "_EMISSION_OFF" };
    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data) {
        if (!shader.name.StartsWith("Hidden") && !keep.Contains(shader.name)) { data.Clear(); return; }
        var kws = new List<ShaderKeyword>();
        foreach (var k in drop) kws.Add(new ShaderKeyword(shader, k));
        for (int i = data.Count - 1; i >= 0; i--)
            foreach (var k in kws) if (data[i].shaderKeywordSet.IsEnabled(k)) { data.RemoveAt(i); break; }
    }
}
