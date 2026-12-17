#pragma once
#include "CoreMinimal.h"
#include "Engine/DataTable.h"
#include "DepartureLine.generated.h"

/** One line of dialogue or narration. Row name = line id = voice file id (Content/Audio/Voice/<id>). Imported from Data/Lines.csv. */
USTRUCT(BlueprintType)
struct FDepartureLine : public FTableRowBase {
	GENERATED_BODY()
	UPROPERTY(EditAnywhere, BlueprintReadOnly) FString Speaker;
	UPROPERTY(EditAnywhere, BlueprintReadOnly, meta=(MultiLine=true)) FString Text;
	/** False for narration (nar_*), which is shown but not spoken. */
	UPROPERTY(EditAnywhere, BlueprintReadOnly) bool Voiced = true;
};
