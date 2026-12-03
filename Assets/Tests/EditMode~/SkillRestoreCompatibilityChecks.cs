using System;
using Relic.Gameplay.Data;

// Dependency-light checks, also runnable against production store/database sources outside Unity.
public static class SkillRestoreCompatibilityChecks
{
    public static void Run()
    {
        var master = new CharacterMasterData { CharacterId = "Char_03", PassiveSkill1 = "S_Passive_301",
            UniqueSkill1 = "S_Unique_301", CharacterSkill1 = "S_Ability_301" };
        var db = new SkillDatabase();
        db.Initialize(new[] {
            new SkillMasterData { SkillId = "S_Passive_301" },
            new SkillMasterData { SkillId = "S_Unique_301" },
            new SkillMasterData { SkillId = "S_Ability_301" },
            new SkillMasterData { SkillId = "S_Unique_302" }
        });
        var c = new CharacterRuntimeData { CharacterId = "Char_03", PassiveSkillId = "S_Passive_05",
            UniqueSkillId = "S_Unique_05", AbilitySkillId = "S_Ability_05",
            EquippedSkillIds = new[] { "S_Unique_05", "S_Ability_05", "S_Core_999", "" } };
        CharacterRuntimeStore.RepairMissingExclusiveSkills(c, master, db);
        Check(c.PassiveSkillId == "S_Passive_301" && c.UniqueSkillId == "S_Unique_301" &&
            c.AbilitySkillId == "S_Ability_301", "Missing skills must use this character's defaults.");
        Check(c.EquippedSkillIds[0] == c.UniqueSkillId && c.EquippedSkillIds[1] == c.AbilitySkillId,
            "Equipment must match repaired exclusive skills.");
        Check(c.EquippedSkillIds[2] == "S_Core_999" && c.EquippedSkillIds[3] == "", "Free slots changed.");
        CharacterRuntimeStore.RepairMissingExclusiveSkills(c, master, db);
        Check(c.UniqueSkillId == "S_Unique_301", "Repair must be idempotent.");
        c.UniqueSkillId = c.EquippedSkillIds[0] = "S_Unique_302";
        c.PassiveSkillId = "";
        CharacterRuntimeStore.RepairMissingExclusiveSkills(c, master, db);
        Check(c.UniqueSkillId == "S_Unique_302" && c.EquippedSkillIds[0] == "S_Unique_302" &&
            c.PassiveSkillId == "", "Valid selection or deliberate empty passive was replaced.");
        c.AbilitySkillId = c.EquippedSkillIds[1] = "S_Ability_05";
        var emptyDb = new SkillDatabase();
        emptyDb.Initialize(Array.Empty<SkillMasterData>());
        CharacterRuntimeStore.RepairMissingExclusiveSkills(c, master, emptyDb);
        Check(c.AbilitySkillId == "S_Ability_05" && c.EquippedSkillIds[1] == "S_Ability_05", "Unready DB mutated state.");
        c.CharacterId = "Char_02";
        CharacterRuntimeStore.RepairMissingExclusiveSkills(c, master, db);
        Check(c.AbilitySkillId == "S_Ability_05", "Wrong character master applied.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
