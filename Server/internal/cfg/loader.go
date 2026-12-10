package cfg

import (
	"encoding/json"
	"os"
	"path/filepath"
)

type GlobalConfig struct {
	BreakBaseMultiplier     float64 `json:"breakBaseMultiplier"`
	CritBaseMultiplier      float64 `json:"critBaseMultiplier"`
	DefaultSuppressRate     float64 `json:"defaultSuppressRate"`
	SuppressArmorDivisor    float64 `json:"suppressArmorDivisor"`
	ArmorReductionCap       float64 `json:"armorReductionCap"`
	ResistReductionCap      float64 `json:"resistReductionCap"`
	MaxEnhanceLevel         int     `json:"maxEnhanceLevel"`
	MaxIllegalModSlots      int     `json:"maxIllegalModSlots"`
	PowerFormulaScale       float64 `json:"powerFormulaScale"`
	ZeroDurabilityEfficiency float64 `json:"zeroDurabilityEfficiency"`
}

type UnlockRule struct {
	ID          string `json:"id"`
	Name        string `json:"name"`
	Category    string `json:"category"`
	UnlockLevel int    `json:"unlockLevel"`
}

type EnhanceCost struct {
	Level        int     `json:"level"`
	MaterialID   int     `json:"materialId"`
	MaterialName string  `json:"materialName"`
	BaseCount    int     `json:"baseCount"`
	Gold         int64   `json:"gold"`
	StatBonusPct float64 `json:"statBonusPct"`
}

type EquipRules struct {
	EnhanceCosts []EnhanceCost `json:"enhanceCosts"`
}

type Tables struct {
	Global      GlobalConfig
	Unlocks     map[string]UnlockRule
	EquipRules  EquipRules
}

func LoadAll(dataDir string) (*Tables, error) {
	t := &Tables{
		Unlocks: make(map[string]UnlockRule),
	}
	if err := readJSON(filepath.Join(dataDir, "global_config.json"), &t.Global); err != nil {
		return nil, err
	}
	var unlockList []UnlockRule
	if err := readJSON(filepath.Join(dataDir, "unlock_rules.json"), &unlockList); err != nil {
		return nil, err
	}
	for _, u := range unlockList {
		t.Unlocks[u.ID] = u
	}
	if err := readJSON(filepath.Join(dataDir, "equip_rules.json"), &t.EquipRules); err != nil {
		return nil, err
	}
	return t, nil
}

func readJSON(path string, target any) error {
	b, err := os.ReadFile(path)
	if err != nil {
		return err
	}
	return json.Unmarshal(b, target)
}
