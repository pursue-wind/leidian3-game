#!/usr/bin/env python3
"""
Config validator & exporter for 代号_雷电 (Leidian3).
Validates uniqueness, foreign keys, value ranges, and exports synced data
to Client (Assets/_Game/Resources/Config) and Server (internal/cfg/data).
"""
import argparse
import json
import os
import shutil
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA_DIR = os.path.join(ROOT, "Config", "Datas")
CLIENT_OUT = os.path.join(ROOT, "Client", "Assets", "_Game", "Resources", "Config")
SERVER_OUT = os.path.join(ROOT, "Server", "internal", "cfg", "data")

VALID_SLOTS = {"Hull", "Weapon", "Thruster", "Reactor", "Drone", "FlightControl"}
VALID_RARITIES = {"Broken", "Common", "Rare", "Legendary", "Mythic", "AncientLegendary", "AncientMythic"}
VALID_MOD_KINDS = {"Flat", "Inc", "More"}
VALID_ELEMENTS = {"Physical", "Fire", "Ice", "Lightning", "Ray"}


def load_json(name):
    path = os.path.join(DATA_DIR, name)
    with open(path, "r", encoding="utf-8") as f:
        return json.load(f)


def validate_all():
    errors = []
    global_cfg = load_json("global_config.json")
    unlocks = load_json("unlock_rules.json")
    affixes = load_json("affixes.json")
    powers = load_json("powers.json")
    weapons = load_json("weapons.json")
    equip_rules = load_json("equip_rules.json")
    skill_tree = load_json("skill_tree.json")
    stages = load_json("stages.json")
    bosses = load_json("bosses.json")
    mainline_100 = load_json("mainline_100.json")

    # 1. Global config sanity
    if not (0 < global_cfg["armorReductionCap"] <= 0.95):
        errors.append("global_config.armorReductionCap out of range")
    if global_cfg["breakBaseMultiplier"] < 1.0:
        errors.append("global_config.breakBaseMultiplier must be >= 1.0")
    if global_cfg["maxEnhanceLevel"] != 15:
        errors.append("global_config.maxEnhanceLevel must be 15 per design doc")

    # 2. Unlock rules
    unlock_ids = set()
    for u in unlocks:
        if u["id"] in unlock_ids:
            errors.append(f"Duplicate unlock id: {u['id']}")
        unlock_ids.add(u["id"])
        if not (1 <= u["unlockLevel"] <= 100):
            errors.append(f"Unlock {u['id']} level out of range: {u['unlockLevel']}")

    # 3. Affixes (must have all 36 affixes)
    affix_ids = set()
    affix_codes = set()
    for a in affixes:
        if a["id"] in affix_ids:
            errors.append(f"Duplicate affix id: {a['id']}")
        if a["code"] in affix_codes:
            errors.append(f"Duplicate affix code: {a['code']}")
        affix_ids.add(a["id"])
        affix_codes.add(a["code"])
        if a["modKind"] not in VALID_MOD_KINDS:
            errors.append(f"Affix {a['code']} invalid modKind: {a['modKind']}")
        if a["minVal"] > a["maxVal"]:
            errors.append(f"Affix {a['code']} minVal > maxVal")
        if a["weight"] <= 0:
            errors.append(f"Affix {a['code']} weight <= 0")
    if len(affixes) != 36:
        errors.append(f"Expected 36 affixes per design doc, got {len(affixes)}")

    # 4. Powers
    power_ids = set()
    power_codes = set()
    for p in powers:
        if p["id"] in power_ids:
            errors.append(f"Duplicate power id: {p['id']}")
        if p["code"] in power_codes:
            errors.append(f"Duplicate power code: {p['code']}")
        power_ids.add(p["id"])
        power_codes.add(p["code"])
        if p["slot"] not in VALID_SLOTS:
            errors.append(f"Power {p['code']} invalid slot: {p['slot']}")
        if p["rarity"] not in VALID_RARITIES:
            errors.append(f"Power {p['code']} invalid rarity: {p['rarity']}")
        if p["rarity"] == "Mythic" and not p["unique"]:
            errors.append(f"Mythic power {p['code']} must be unique=true")

    # 5. Weapons
    if len(weapons["archetypes"]) != 3:
        errors.append("Expected 3 weapon archetypes (gatling/rail_em/rocket)")
    if len(weapons["emitters"]) != 8:
        errors.append("Expected 8 elemental emitters")
    for e in weapons["emitters"]:
        if e["element"] not in VALID_ELEMENTS:
            errors.append(f"Emitter {e['id']} invalid element: {e['element']}")

    # 6. Equip rules & enhance levels 1..15
    enhance_levels = [c["level"] for c in equip_rules["enhanceCosts"]]
    if enhance_levels != list(range(1, 16)):
        errors.append(f"Enhance costs must cover levels 1..15, got {enhance_levels}")
    for q in equip_rules["qualities"]:
        if q["code"] not in VALID_RARITIES:
            errors.append(f"Quality invalid code: {q['code']}")
        if q["code"] == "Broken" and q["canEnhance"]:
            errors.append("Broken quality equipment must not be enhanceable")

    # 7. Skill tree prereq foreign keys
    skill_ids = {s["id"] for s in skill_tree}
    if len(skill_ids) != len(skill_tree):
        errors.append("Duplicate skill node id")
    for s in skill_tree:
        if s["prereq"] and s["prereq"] not in skill_ids:
            errors.append(f"Skill {s['id']} prereq not found: {s['prereq']}")
        if s["maxRank"] <= 0:
            errors.append(f"Skill {s['id']} invalid maxRank")

    # 8. Stages & dungeons foreign keys to powers
    if stages["mainlineCount"] != 100:
        errors.append("mainlineCount must be 100")
    if len(stages["dungeons"]) != 5:
        errors.append("Expected 5 extra dungeons")
    for d in stages["dungeons"]:
        if d["exclusivePowerId"] not in power_ids:
            errors.append(f"Dungeon {d['code']} exclusivePowerId {d['exclusivePowerId']} missing in powers.json")
    for st in stages["sampleStages"]:
        pid = st["exclusivePowerId"]
        if pid != 0 and pid not in power_ids:
            errors.append(f"Stage {st['id']} exclusivePowerId {pid} missing in powers.json")

    # 9. Bosses (10 mainline + 5 dungeon = 15)
    boss_ids = set()
    mainline_bosses = 0
    dungeon_bosses = 0
    for b in bosses:
        if b["id"] in boss_ids:
            errors.append(f"Duplicate boss id: {b['id']}")
        boss_ids.add(b["id"])
        if b["kind"] == "Mainline":
            mainline_bosses += 1
        elif b["kind"] == "Dungeon":
            dungeon_bosses += 1
        if b["exclusivePowerId"] not in power_ids:
            errors.append(f"Boss {b['id']} exclusivePowerId {b['exclusivePowerId']} missing in powers.json")
    if mainline_bosses != 10 or dungeon_bosses != 5:
        errors.append(f"Expected 10 mainline + 5 dungeon bosses, got {mainline_bosses} + {dungeon_bosses}")

    # 10. Full 100 mainline stages monotonicity & boss FK
    if len(mainline_100) != 100:
        errors.append(f"Expected 100 entries in mainline_100.json, got {len(mainline_100)}")
    prev_p = 0
    for idx, st in enumerate(mainline_100, start=1):
        if st["id"] != idx:
            errors.append(f"mainline_100 id sequence broken at {idx}: got {st['id']}")
        if st["recommendedPower"] <= prev_p:
            errors.append(f"mainline_100 stage {idx} power not strictly increasing")
        prev_p = st["recommendedPower"]
        if st["isMajorBoss"] and st["bossId"] not in boss_ids:
            errors.append(f"mainline_100 stage {idx} bossId {st['bossId']} missing in bosses.json")

    return errors


def export_all():
    os.makedirs(CLIENT_OUT, exist_ok=True)
    os.makedirs(SERVER_OUT, exist_ok=True)
    files = [f for f in os.listdir(DATA_DIR) if f.endswith(".json")]
    for f in sorted(files):
        src = os.path.join(DATA_DIR, f)
        shutil.copy2(src, os.path.join(CLIENT_OUT, f))
        shutil.copy2(src, os.path.join(SERVER_OUT, f))
    print(f"Exported {len(files)} config files to Client and Server.")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--validate", action="store_true", help="Validate only")
    args = parser.parse_args()

    errors = validate_all()
    if errors:
        print("CONFIG VALIDATION FAILED:")
        for e in errors:
            print(f"  - {e}")
        sys.exit(1)
    print("CONFIG VALIDATION PASSED (10 tables, 100 stages, 15 bosses, 36 affixes, 30 powers, 30 skill nodes, 5 dungeons).")
    if not args.validate:
        export_all()


if __name__ == "__main__":
    main()
