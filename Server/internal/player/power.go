package player

import (
	"math"

	"leidian3/server/internal/cfg"
)

// StatSnapshot mirrors Leidian.Numeric.StatSheet fields used in F2.6 PowerCalculator.
type StatSnapshot struct {
	HP           float64 `json:"hp"`
	Armor        float64 `json:"armor"`
	ShieldMax    float64 `json:"shieldMax"`
	TrueShield   float64 `json:"trueShield"`
	DmgReduction float64 `json:"dmgReduction"`
	DodgeChance  float64 `json:"dodgeChance"`
	BaseDamage   float64 `json:"baseDamage"`
	AttackSpeed  float64 `json:"attackSpeed"`
	CritRate     float64 `json:"critRate"`
	CritDmg      float64 `json:"critDmg"`
	DmgFire      float64 `json:"dmgFire"`
	DmgIce       float64 `json:"dmgIce"`
	DmgLightning float64 `json:"dmgLightning"`
	DmgRay       float64 `json:"dmgRay"`
}

// ComputePower implements the exact same formula as Client PowerCalculator.cs (F2.6 / Q16).
func ComputePower(s StatSnapshot, g cfg.GlobalConfig) int {
	baseDmg := math.Max(1.0, s.BaseDamage)
	atkSpeed := math.Max(0.1, s.AttackSpeed)
	critRate := math.Min(1.0, math.Max(0.0, s.CritRate))
	critMult := g.CritBaseMultiplier + math.Max(0.0, s.CritDmg)
	critExpect := 1.0 + critRate*(critMult-1.0)

	elemAvg := (math.Max(0.0, s.DmgFire) +
		math.Max(0.0, s.DmgIce) +
		math.Max(0.0, s.DmgLightning) +
		math.Max(0.0, s.DmgRay)) * 0.25

	expectedDPS := baseDmg * atkSpeed * critExpect * (1.0 + elemAvg)

	hp := math.Max(1.0, s.HP)
	shield := math.Max(0.0, s.ShieldMax+s.TrueShield)
	armor := math.Max(0.0, s.Armor)
	armorRed := math.Min(armor/(armor+100.0), g.ArmorReductionCap)
	dmgRed := math.Min(0.75, math.Max(0.0, s.DmgReduction))
	dodge := math.Min(0.60, math.Max(0.0, s.DodgeChance))

	mitigator := (1.0 - armorRed) * (1.0 - dmgRed) * (1.0 - dodge)
	if mitigator < 0.05 {
		mitigator = 0.05
	}
	ehp := (hp + shield) / mitigator

	scale := g.PowerFormulaScale
	if scale <= 0 {
		scale = 1.0
	}
	return int(math.Round(math.Sqrt(expectedDPS*ehp) * scale))
}

func IsFeatureUnlocked(tables *cfg.Tables, featureID string, playerLevel int) bool {
	rule, ok := tables.Unlocks[featureID]
	if !ok {
		return false
	}
	return playerLevel >= rule.UnlockLevel
}
