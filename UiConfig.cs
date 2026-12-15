using BrilliantSkies.PlayerProfiles;
using BrilliantSkies.Ui.Consoles;
using BrilliantSkies.Ui.Consoles.Interpretters.Subjective.Choices;
using BrilliantSkies.Ui.Consoles.Segments;
using BrilliantSkies.Ui.Tips;

namespace TTHPotateUI
{
    // Saved by the game with the other options, in profile.TTHPotateUI.
    public class UiConfig : ProfileModule<UiConfig.Data>
    {
        public class Data
        {
            public bool Enabled = true; // launcher look; off = the game's own menus, without removing the mod
        }

        public override ModuleType ModuleType => ModuleType.Options;
        protected override string FilenameAndExtension => "profile.TTHPotateUI";
        public Data D => Internal;
        public static UiConfig Get() => ProfileManager.Instance.GetModule<UiConfig>();
        public static bool On => Get()?.D.Enabled ?? true;
    }

    // An Options tab, there in both looks, to switch between them.
    public class UiScreen : SuperScreen<UiConfig>
    {
        public UiScreen(ConsoleWindow window, UiConfig config) : base(window, config) { }

        public override Content Name => new Content("TTH Potate UI", new ToolTip("The game's menus in the look of the launcher", 200f));

        public override void Build()
        {
            ScreenSegmentTable t = CreateTableSegment(1, 2);
            t.SqueezeTable = false;
            t.NameWhereApplicable = "Menu look";
            t.AddInterpretter(SubjectiveToggle<UiConfig>.Quick(_focus, "Launcher look (off = the game's original menus)",
                new ToolTip("Switch between the launcher look of TTH Potate UI and the game's original menus. Takes effect at once.", 260f),
                (c, b) => { c.D.Enabled = b; ProfileManager.Instance.Save(m => m is UiConfig); Theme.Refresh(); }, c => c.D.Enabled));
        }
    }
}
