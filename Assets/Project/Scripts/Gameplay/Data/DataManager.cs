using UnityEngine;
using Relic.Gameplay.Data;

public class DataManager : Singleton<DataManager>
{
    [Header("Asset Databases")]
    [SerializeField] private CharacterPrefabDatabase characterPrefabDatabase;
    [SerializeField] private SkillIconDatabase skillIconDatabase;
    [SerializeField] private RelicIconDatabase relicIconDatabase;
    [SerializeField] private MonsterPrefabDatabase monsterPrefabDatabase;
    [SerializeField] private MonsterIconDatabase monsterIconDatabase;
    [SerializeField] private MonsterSkillIconDatabase monsterSkillIconDatabase;
    [SerializeField] private ActionTypeIconDatabase actionTypeIconDatabase;
    [SerializeField] private CharacterIconDatabase characterIconDatabase;
    [SerializeField] private RuneIconDatabase runeIconDatabase;
    [SerializeField] private StatusEffectIconDatabase statusEffectIconDatabase;
    [SerializeField] private MapNodeIconDatabase mapNodeIconDatabase;
    [SerializeField] private SkillRangeIconDatabase skillRangeIconDatabase;
    [SerializeField] private ItemIconDatabase itemIconDatabase;
    [SerializeField] private GridEffectSpriteDatabase gridEffectSpriteDatabase;
    [SerializeField] private SkillAttackOverrideDatabase skillAttackOverrideDatabase;
    [SerializeField] private SkillVfxDatabase skillVfxDatabase;
    [SerializeField] private SkillRewardPoolDatabase skillRewardPoolDatabase;
    [SerializeField] private MapVisualDatabase mapVisualDatabase;
    [SerializeField] private TutorialRoomDatabase tutorialRoomDatabase;
    [SerializeField] private ErosionIconDatabase erosionIconDatabase;

    [SerializeField] private MonsterSkillAttackOverrideDatabase monsterSkillAttackOverrideDatabase;
    [SerializeField] private MonsterSkillVfxDatabase monsterSkillVfxDatabase;
    public MonsterSkillAttackOverrideDatabase MonsterSkillAttackOverrideDatabase => monsterSkillAttackOverrideDatabase;
    public MonsterSkillVfxDatabase MonsterSkillVfxDatabase => monsterSkillVfxDatabase;

    private DataBootstrap dataBootstrap = new();

    public CharacterDatabase CharacterDatabase => dataBootstrap.CharacterDatabase;
    public CharacterIconDatabase CharacterIconDatabase => characterIconDatabase;
    public CharacterPrefabDatabase CharacterPrefabDatabase => characterPrefabDatabase;
    public SkillDatabase SkillDatabase => dataBootstrap.SkillDatabase;
    public SkillIconDatabase SkillIconDatabase => skillIconDatabase;
    public SkillRangeIconDatabase SkillRangeIconDatabase => skillRangeIconDatabase;
    public RelicIconDatabase RelicIconDatabase => relicIconDatabase;
    public RangeDatabase RangeDatabase => dataBootstrap.RangeDatabase;
    public RuneIconDatabase RuneIconDatabase => runeIconDatabase;
    public EffectDatabase EffectDatabase => dataBootstrap.EffectDatabase;
    public RelicDatabase RelicDatabase => dataBootstrap.RelicDatabase;
    public CompoundDatabase CompoundDatabase => dataBootstrap.CompoundDatabase;
    public StatusEffectIconDatabase StatusEffectIconDatabase => statusEffectIconDatabase;
    public ActionTypeIconDatabase ActionTypeIconDatabase => actionTypeIconDatabase;
    public MapNodeIconDatabase MapNodeIconDatabase => mapNodeIconDatabase;
    public BattleMapDatabase BattleMapDatabase => dataBootstrap.BattleMapDatabase;
    public MonsterDatabase MonsterDatabase => dataBootstrap.MonsterDatabase;
    [SerializeField] private MonsterMechanicDatabase monsterMechanicDatabase;
    public MonsterMechanicDatabase MonsterMechanicDatabase => monsterMechanicDatabase;
    public MonsterPrefabDatabase MonsterPrefabDatabase => monsterPrefabDatabase;
    public MonsterIconDatabase MonsterIconDatabase => monsterIconDatabase;
    public MonsterSkillIconDatabase MonsterSkillIconDatabase => monsterSkillIconDatabase;
    public MapDatabase MapDatabase => dataBootstrap.MapDatabase;
    public EventDatabase EventDatabase => dataBootstrap.EventDatabase;
    public MonsterSkillDatabase MonsterSkillDatabase => dataBootstrap.MonsterSkillDatabase;
    public MonsterPatternInfoDatabase MonsterPatternInfoDatabase => dataBootstrap.MonsterPatternInfoDatabase;
    public RuneDatabase RuneDatabase => dataBootstrap.RuneDatabase;
    public RewardTableDatabase RewardTableDatabase => dataBootstrap.RewardTableDatabase;
    public ItemDatabase ItemDatabase => dataBootstrap.ItemDatabase;
    public ItemIconDatabase ItemIconDatabase => itemIconDatabase;
    public GridEffectDatabase GridEffectDatabase => dataBootstrap.GridEffectDatabase;
    public GridEffectSpriteDatabase GridEffectSpriteDatabase => gridEffectSpriteDatabase;
    public SkillAttackOverrideDatabase SkillAttackOverrideDatabase => skillAttackOverrideDatabase;
    public SkillVfxDatabase SkillVfxDatabase => skillVfxDatabase;
    public SkillRewardPoolDatabase SkillRewardPoolDatabase => skillRewardPoolDatabase;
    public MapVisualDatabase MapVisualDatabase => mapVisualDatabase;
    public ErosionDatabase ErosionDatabase => dataBootstrap.ErosionDatabase;
    public System.Collections.Generic.IReadOnlyList<ElricDialogueData> ElricDialogue => dataBootstrap.ElricDialogue;
    public System.Collections.Generic.IReadOnlyList<GuidePageData> GuidePages => dataBootstrap.GuidePages;
    public TutorialDatabase TutorialDatabase => dataBootstrap.TutorialDatabase;
    public TutorialRoomDatabase TutorialRoomDatabase => tutorialRoomDatabase;
    public ErosionIconDatabase ErosionIconDatabase => erosionIconDatabase;
    public Relic.Gameplay.Battle.BattleRandomState RandomState { get; } = new();
    public CharacterRuntimeStore CharacterRuntimeStore { get; private set; } = new();
    public PartyRuntimeStore PartyRuntimeStore { get; private set; } = new();
    public SkillRuntimeStore SkillRuntimeStore { get; private set; } = new();
    public SkillEquipService SkillEquipService { get; private set; }
    public MapRuntimeStore MapRuntimeStore { get; private set; } = new();
    public PlayerRuntimeStore PlayerRuntimeStore { get; private set; } = new();
    public BattleRuntimeStore BattleRuntimeStore { get; private set; } = new();
    public LobbyRuntimeStore LobbyRuntimeStore { get; private set; } = new();
    protected override void Awake()
    {
        // 씬 전환 중 새 DataManager가 유효한 ErosionIconDatabase를 가지고 있고
        // 기존 싱글톤의 참조만 비어 있다면 중복 오브젝트가 제거되기 전에 참조만 전달합니다.
        // 전투 침식도 아이콘은 로비에서 확보한 Sprite 캐시를 우선 사용합니다.
        DataManager existing = Instance;
        if (existing != null && existing != this)
        {
            // 씬 전환 중 새 DataManager에만 연결된 DB가 있다면
            // 삭제되기 전에 기존 싱글톤으로 넘겨 런타임 참조가 유실되지 않게 합니다.
            if (existing.erosionIconDatabase == null && erosionIconDatabase != null)
            {
                existing.erosionIconDatabase = erosionIconDatabase;
                existing.erosionIconDatabase.Initialize();
            }

            if (existing.actionTypeIconDatabase == null && actionTypeIconDatabase != null)
            {
                existing.actionTypeIconDatabase = actionTypeIconDatabase;
                existing.actionTypeIconDatabase.Initialize();
            }

            if (existing.monsterSkillAttackOverrideDatabase == null && monsterSkillAttackOverrideDatabase != null)
                existing.monsterSkillAttackOverrideDatabase = monsterSkillAttackOverrideDatabase;
            if (existing.monsterSkillVfxDatabase == null && monsterSkillVfxDatabase != null)
                existing.monsterSkillVfxDatabase = monsterSkillVfxDatabase;

            if (existing.monsterSkillIconDatabase == null && monsterSkillIconDatabase != null)
                existing.monsterSkillIconDatabase = monsterSkillIconDatabase;
        }

        base.Awake();

        if (IsDuplicateInstance)
            return;
    }

    public void Initialize()
    {
        dataBootstrap.SetCharacterPrefabDatabase(characterPrefabDatabase);
        dataBootstrap.SetSkillIconDatabase(skillIconDatabase);
        dataBootstrap.SetSkillRangeIconDatabase(skillRangeIconDatabase);
        dataBootstrap.SetMonsterPrefabDatabase(monsterPrefabDatabase);
        dataBootstrap.SetCharacterIconDatabase(characterIconDatabase);
        dataBootstrap.SetMapNodeIconDatabase(mapNodeIconDatabase);

        dataBootstrap.LoadAllData();

        if (mapNodeIconDatabase != null)
            mapNodeIconDatabase.Initialize();

        if (monsterIconDatabase != null)
            monsterIconDatabase.Initialize();

        if (actionTypeIconDatabase != null)
            actionTypeIconDatabase.Initialize();

        if (gridEffectSpriteDatabase != null)
            gridEffectSpriteDatabase.Initialize();

        if (skillAttackOverrideDatabase != null)
            skillAttackOverrideDatabase.Initialize();

        if (skillVfxDatabase != null)
            skillVfxDatabase.Initialize();

        if (mapVisualDatabase != null)
            mapVisualDatabase.Initialize();

        if (erosionIconDatabase != null)
            erosionIconDatabase.Initialize();

        SkillEquipService = new SkillEquipService(CharacterRuntimeStore);
    }
}
