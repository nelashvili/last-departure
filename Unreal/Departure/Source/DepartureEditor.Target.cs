using UnrealBuildTool;
public class DepartureEditorTarget : TargetRules {
	public DepartureEditorTarget(TargetInfo Target) : base(Target) {
		Type = TargetType.Editor;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("Departure");
	}
}
