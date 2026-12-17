using UnityEditor;
using UnityEngine;
// Resources/Sfx: decompress on load so Foley can read samples (GetData) and blend them with the synth layer.
class SfxImport : AssetPostprocessor {
    void OnPreprocessAudio(){
        if(!assetPath.Contains("/Resources/Sfx/"))return;
        var a=(AudioImporter)assetImporter;var s=a.defaultSampleSettings;
        s.loadType=AudioClipLoadType.DecompressOnLoad;s.compressionFormat=AudioCompressionFormat.Vorbis;s.quality=.6f;
        a.defaultSampleSettings=s;a.forceToMono=false;a.loadInBackground=false;
    }
}
