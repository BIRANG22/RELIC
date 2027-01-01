using NUnit.Framework;
using Relic.Gameplay.Data;

public class EffectHoverTooltipTests
{
    [TestCase("보유한 방어도만큼 피해를 막는다.")]
    [TestCase("직접 공격에 맞으면 내려찍기로 반격한다.")]
    [TestCase("마나를 수치만큼 즉시 회복한다.")]
    public void OrdinaryWordsStayPlain(string text)
    {
        Assert.AreEqual(text, UnitStatusEffectTooltipItemUI.FormatTooltipDescription(text));
    }

    [TestCase("effecticon:E_Armor")]
    [TestCase("gridicon:GR_Test")]
    public void HoverKeepsColorAndNumbersWithoutCreatingLinks(string id)
    {
        string source = $"<link=\"{id}\"><u><color=#7295D6>방어도</color></u></link> 3";
        string result = UnitStatusEffectTooltipItemUI.FormatTooltipDescription(source);
        Assert.AreEqual("<color=#7295D6>방어도</color> <color=#FFC978><size=+2>3</size></color>", result);
        Assert.IsEmpty(SkillDescriptionFormatter.ExtractLinkedEffectIds(result));
    }

    [Test]
    public void EffectTokensRemainInteractiveOnlyInSource()
    {
        const string token = "{E_Mana}";
        string source = RelicDescriptionFormatter.Format(token);
        Assert.That(source, Does.Contain("effecticon:E_Mana").And.Contain("<u>"));
        string tooltip = UnitStatusEffectTooltipItemUI.FormatTooltipDescription(token);
        Assert.That(tooltip, Does.Contain("<color=").And.Not.Contain("<link").And.Not.Contain("<u>"));
    }
}
