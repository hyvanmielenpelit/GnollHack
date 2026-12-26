using System;
using System.Collections.Generic;
using Xunit;

namespace GnollHackX.UnitTests
{
    /* Macros and key states shared by the macro tests */
    internal static class MacroTestData
    {
        public static GHMacroStep Do(string target, int count = 1)
        {
            GHKeyTarget t;
            Assert.True(GHKeyCode.TryParseTarget(target, out t), "target " + target);
            return GHMacroStep.FromAction(t, count);
        }

        public static GHMacroStep Dir(GHMacroDirection direction)
        {
            return GHMacroStep.FromDirection(direction);
        }

        public static GHMacro Make(string id, string name, params GHMacroStep[] steps)
        {
            return new GHMacro(id, name, steps);
        }

        public static GHMacro KickWest
        {
            get { return Make("3f2a9c01", "Kick west", Do("kick"), Dir(GHMacroDirection.W)); }
        }

        /* A macro with a command that has no key by default */
        public static GHMacro ShowTerrain
        {
            get { return Make("0a0b0c0d", "Show terrain", Do("search", 5), Do("terrain")); }
        }
    }

    /* Covers GHMacroStep, GHMacro and GHMacroSet: display texts, what can be a step, validation, the MACRO line and
       the immutable set */
    public class GHMacroTests
    {
        private static GHKeyBindingCatalog Catalog
        {
            get { return KeyBindingTestData.Catalog; }
        }

        private static GHMacroStep Do(string target, int count = 1)
        {
            return MacroTestData.Do(target, count);
        }

        private static GHMacroStep Dir(GHMacroDirection direction)
        {
            return MacroTestData.Dir(direction);
        }

        private static GHMacro Make(params GHMacroStep[] steps)
        {
            return MacroTestData.Make("01234567", "Mine", steps);
        }

        private static GHMacro Named(string name)
        {
            return MacroTestData.Make("01234567", name, Do("kick"));
        }

        /* ---------- Texts ---------- */

        [Fact]
        public void DisplayTexts()
        {
            Assert.Equal("Wait \u00D7 200", Do("wait", 200).DisplayText(false));
            Assert.Equal("Kick", Do("kick").DisplayText(false));
            Assert.Equal("Run north", Do("move.n.run").DisplayText(false));
            Assert.Equal("West", Dir(GHMacroDirection.W).DisplayText(false));
            Assert.Equal("North-east", Dir(GHMacroDirection.NE).DisplayText(false));
            Assert.Equal("Up", Dir(GHMacroDirection.Up).DisplayText(false));
            Assert.Equal("Yourself", Dir(GHMacroDirection.Self).DisplayText(false));
            Assert.Equal("Kick, West", MacroTestData.KickWest.StepsDisplayText(false));
            Assert.Equal("Wait \u00D7 200", GHMacroSet.BuiltInOnly.Find("rest").StepsDisplayText(true));
        }

        [Fact]
        public void Step_KindsAndCounts()
        {
            GHMacroStep direction = Dir(GHMacroDirection.SE);
            Assert.True(direction.IsDirection);
            Assert.Equal(1, direction.Count);
            Assert.Equal(GHKeyTargetKind.None, direction.Action.Kind);
            GHMacroStep action = Do("wait", 200);
            Assert.False(action.IsDirection);
            Assert.Equal(200, action.Count);
            Assert.Equal(GHKeyTarget.FromName("wait"), action.Action);
        }

        [Fact]
        public void TargetNames()
        {
            GHMacro macro = MacroTestData.KickWest;
            Assert.Equal("macro.3f2a9c01", macro.TargetName);
            Assert.Equal(GHKeyTarget.FromName("macro.3f2a9c01"), macro.Target);
            Assert.False(macro.IsBuiltIn);
            Assert.True(GHMacro.IsMacroName("macro.rest"));
            Assert.False(GHMacro.IsMacroName("kick"));
            Assert.False(GHMacro.IsMacroName(null));
            Assert.Equal(GHKeyContextKind.Play, GHKeyCode.ContextOfName(macro.TargetName));

            GHKeyTarget parsed;
            Assert.True(GHKeyCode.TryParseTarget(macro.TargetName, out parsed));
            Assert.Equal(macro.Target, parsed);
        }

        [Fact]
        public void NewId_IsEightLowerCaseHexDigits()
        {
            int i;
            for (i = 0; i < 50; i++)
                Assert.True(GHMacro.IsValidUserId(GHMacro.NewId()));
            Assert.False(GHMacro.IsValidUserId("3F2A9C01"));
            Assert.False(GHMacro.IsValidUserId("3f2a9c0"));
            Assert.False(GHMacro.IsValidUserId("rest"));
            Assert.False(GHMacro.IsValidUserId("search20"));
            Assert.False(GHMacro.IsValidUserId(null));
        }

        /* ---------- What can be a step ---------- */

        [Theory]
        [InlineData("kick", true)]
        [InlineData("zapquick", true)]
        [InlineData("wait", true)]
        [InlineData("terrain", true)]
        [InlineData("wizwish", true)]
        [InlineData("fight", true)]
        [InlineData("run", true)]
        [InlineData("rush", true)]
        [InlineData("nopickup", true)]
        [InlineData("run.nopickup", true)]
        [InlineData("move.w", true)]
        [InlineData("move.w.far", true)]
        [InlineData("move.w.run", true)]
        [InlineData("move.up", true)]
        [InlineData("macro.rest", false)]
        [InlineData("#", false)]
        [InlineData("count", false)]
        [InlineData("count2", false)]
        [InlineData("repeat", false)]
        [InlineData("repeat.alternate", false)]
        [InlineData("reqmenu", false)]
        [InlineData("save", false)]
        [InlineData("quit", false)]
        [InlineData("run.numpad", false)]
        [InlineData("fight.numpad", false)]
        [InlineData("doinv", false)]
        [InlineData("doseeworn", false)]
        [InlineData("redraw", false)]
        [InlineData("redraw.numpad", false)]
        [InlineData("getpos.self", false)]
        [InlineData("getdir.self", false)]
        [InlineData("shell", false)]
        [InlineData("suspend", false)]
        [InlineData("frobnicate", false)]
        [InlineData("gui.gamemenu", false)]
        [InlineData("key:a", false)]
        [InlineData("nothing", false)]
        public void IsAllowedStep_AndValidateAgree(string target, bool allowed)
        {
            GHMacroStep step = Do(target);
            Assert.Equal(allowed, GHMacro.IsAllowedStep(step.Action, Catalog));
            string message = Make(step).Validate(Catalog);
            if (allowed)
                Assert.Null(message);
            else
                Assert.EndsWith(" can't be used in a macro.", message);
        }

        [Fact]
        public void NeedsDirection_ThePrefixes()
        {
            foreach (string name in new string[] { "fight", "run", "rush", "nopickup", "run.nopickup" })
                Assert.True(GHMacro.NeedsDirection(GHKeyTarget.FromName(name)), name);
            Assert.False(GHMacro.NeedsDirection(GHKeyTarget.FromName("kick")));
            Assert.False(GHMacro.NeedsDirection(GHKeyTarget.FromMove(GHMoveDir.W, GHMoveMode.Run)));
        }

        /* ---------- Validation ---------- */

        [Fact]
        public void Validate_Names()
        {
            Assert.Null(Named("Mine").Validate(Catalog));
            Assert.Equal("Type a name for the macro.", Named("").Validate(Catalog));
            Assert.Equal("Type a name for the macro.", Named(" \t").Validate(Catalog));
            Assert.Null(Named(" " + new string('x', 40) + " ").Validate(Catalog));
            Assert.Equal("Use at most 40 characters.", Named(new string('x', 41)).Validate(Catalog));
        }

        [Fact]
        public void Validate_StepsAndCounts()
        {
            Assert.Equal("Add at least one command.", Make().Validate(Catalog));
            List<GHMacroStep> steps = new List<GHMacroStep>();
            int i;
            for (i = 0; i < GHMacro.MaxSteps; i++)
                steps.Add(Do("search"));
            Assert.Null(Make(steps.ToArray()).Validate(Catalog));
            steps.Add(Do("search"));
            Assert.Equal("A macro can have at most 12 steps.", Make(steps.ToArray()).Validate(Catalog));

            Assert.Null(Make(Do("search", 1)).Validate(Catalog));
            Assert.Null(Make(Do("search", 999)).Validate(Catalog));
            Assert.Equal("Use a count from 1 to 999.", Make(Do("search", 0)).Validate(Catalog));
            Assert.Equal("Use a count from 1 to 999.", Make(Do("search", 1000)).Validate(Catalog));
        }

        [Fact]
        public void Validate_Directions()
        {
            Assert.Equal("A macro must start with a command.", Make(Dir(GHMacroDirection.W), Do("kick")).Validate(Catalog));
            Assert.Equal("A direction must follow a command.",
                Make(Do("kick"), Dir(GHMacroDirection.W), Dir(GHMacroDirection.W)).Validate(Catalog));
            Assert.Null(MacroTestData.KickWest.Validate(Catalog));
            Assert.Null(Make(Do("fight"), Dir(GHMacroDirection.W), Do("kick")).Validate(Catalog));
            Assert.Null(Make(Do("search"), Do("fight")).Validate(Catalog));
            Assert.Equal("Add a direction after Fight (prefix).", Make(Do("fight"), Do("kick")).Validate(Catalog));
        }

        [Fact]
        public void Validate_LongStepsAreAllowedInEveryPosition()
        {
            Assert.Null(Make(Do("wait", 200), Do("kick"), Dir(GHMacroDirection.W)).Validate(Catalog));
            Assert.Null(Make(Do("search"), Do("wait", 200), Do("search", 20)).Validate(Catalog));
            Assert.Null(Make(Do("kick"), Dir(GHMacroDirection.W), Do("wait", 999)).Validate(Catalog));
        }

        /* ---------- Lines ---------- */

        [Fact]
        public void Line_RoundTripsEveryKindOfStep()
        {
            List<GHMacroStep> steps = new List<GHMacroStep>();
            steps.Add(Do("wait", 200));
            steps.Add(Do("move.nw.far", 3));
            steps.Add(Do("fight"));
            steps.Add(Dir(GHMacroDirection.Self));
            GHMacro macro = MacroTestData.Make("0011aaff", "Mixed", steps.ToArray());
            Assert.Equal("MACRO=0011aaff:200*wait,3*move.nw.far,fight,dir.self:Mixed", macro.ToLine());
            GHMacro parsed;
            Assert.True(GHMacro.TryParseLine(macro.ToLine(), out parsed));
            Assert.Equal(macro.ToLine(), parsed.ToLine());
            Assert.Equal("Mixed", parsed.Name);
            Assert.Equal(4, parsed.Steps.Count);
            Assert.Equal(200, parsed.Steps[0].Count);
            Assert.Equal(GHKeyTarget.FromMove(GHMoveDir.NW, GHMoveMode.Far), parsed.Steps[1].Action);
            Assert.True(parsed.Steps[3].IsDirection);

            foreach (GHMacroDirection d in Enum.GetValues(typeof(GHMacroDirection)))
            {
                Assert.True(GHMacro.TryParseLine(Make(Do("kick"), Dir(d)).ToLine(), out parsed));
                Assert.Equal(d, parsed.Steps[1].Direction);
            }
            Assert.Equal("MACRO=3f2a9c01:kick,dir.w:Kick west", MacroTestData.KickWest.ToLine());
        }

        [Fact]
        public void Line_TheNameCanHoldColonsCommasAndOtherScripts()
        {
            foreach (string name in new string[] { "A: b, c = d:", "Potki länteen ⚔" })
            {
                GHMacro parsed;
                Assert.True(GHMacro.TryParseLine(Named(name).ToLine(), out parsed));
                Assert.Equal(name, parsed.Name);
            }
        }

        [Fact]
        public void Line_KeepsACommandThisVersionDoesNotKnow()
        {
            GHMacro parsed;
            Assert.True(GHMacro.TryParseLine("MACRO=01234567:5*frobnicate,dir.n:New", out parsed));
            Assert.Equal("MACRO=01234567:5*frobnicate,dir.n:New", parsed.ToLine());
            Assert.NotNull(parsed.Validate(Catalog));
        }

        [Theory]
        [InlineData("")]
        [InlineData("KEYMAP=<f5>:kick")]
        [InlineData("MACRO=01234567")]
        [InlineData("MACRO=01234567:kick")]
        [InlineData("MACRO=01234567:kick:")]
        [InlineData("MACRO=01234567::Mine")]
        [InlineData("MACRO=rest:kick:Mine")]
        [InlineData("MACRO=search20:kick:Mine")]
        [InlineData("MACRO=0123456:kick:Mine")]
        [InlineData("MACRO=0123456G:kick:Mine")]
        [InlineData("MACRO=01234567:0*kick:Mine")]
        [InlineData("MACRO=01234567:1000*kick:Mine")]
        [InlineData("MACRO=01234567:-1*kick:Mine")]
        [InlineData("MACRO=01234567:x*kick:Mine")]
        [InlineData("MACRO=01234567:*kick:Mine")]
        [InlineData("MACRO=01234567:5*dir.w:Mine")]
        [InlineData("MACRO=01234567:kick,dir.q:Mine")]
        [InlineData("MACRO=01234567:kick,,kick:Mine")]
        [InlineData("MACRO=01234567:move.q:Mine")]
        [InlineData("MACRO=01234567:macro.rest:Mine")]
        [InlineData("MACRO=01234567:gui.gamemenu:Mine")]
        [InlineData("MACRO=01234567:nothing:Mine")]
        [InlineData("MACRO=01234567:k,k,k,k,k,k,k,k,k,k,k,k,k:Mine")]
        public void Line_RejectsWhatItCannotRead(string line)
        {
            GHMacro parsed;
            Assert.False(GHMacro.TryParseLine(line, out parsed));
            Assert.Null(parsed);
        }

        /* ---------- The set ---------- */

        [Fact]
        public void Set_HasTheBuiltIns()
        {
            GHMacroSet set = GHMacroSet.BuiltInOnly;
            Assert.Equal(2, set.BuiltIns.Count);
            Assert.Empty(set.UserMacros);
            GHMacro rest = set.Find("rest");
            Assert.Equal("Rest", rest.Name);
            Assert.True(rest.IsBuiltIn);
            Assert.Equal("200*wait", Assert.Single(rest.Steps).ToText());
            GHMacro search = set.FindByTargetName("macro.search20");
            Assert.Equal("Search 20", search.Name);
            Assert.Equal("20*search", Assert.Single(search.Steps).ToText());
            foreach (GHMacro macro in set.BuiltIns)
                Assert.Null(macro.Validate(Catalog));
            Assert.Null(set.Find("3f2a9c01"));
            Assert.Null(set.Find(null));
            Assert.Null(set.FindByTargetName("rest"));
            Assert.Null(set.FindByTargetName(null));
        }

        [Fact]
        public void Set_WithAndWithout()
        {
            GHMacro b = MacroTestData.Make("00000001", "beta", Do("kick"));
            GHMacro a = MacroTestData.Make("00000002", "Alpha", Do("kick"));
            GHMacroSet set = GHMacroSet.BuiltInOnly.With(b).With(a);
            Assert.Empty(GHMacroSet.BuiltInOnly.UserMacros);
            Assert.Equal(new string[] { "Alpha", "beta" }, new string[] { set.UserMacros[0].Name, set.UserMacros[1].Name });
            List<GHMacro> all = new List<GHMacro>(set.All);
            Assert.Equal(4, all.Count);
            Assert.True(all[0].IsBuiltIn);

            GHMacroSet renamed = set.With(MacroTestData.Make("00000001", "Aaa", Do("search")));
            Assert.Equal(2, renamed.UserMacros.Count);
            Assert.Equal("Aaa", renamed.UserMacros[0].Name);
            Assert.Equal("beta", set.Find("00000001").Name);

            Assert.Same(set, set.With(MacroTestData.Make("rest", "Mine", Do("kick"))));
            Assert.Equal("Rest", new GHMacroSet(new GHMacro[] { MacroTestData.Make("rest", "Mine", Do("kick")) }).Find("rest").Name);
            Assert.Null(set.Without("00000001").Find("00000001"));
            Assert.NotNull(set.Without("rest").Find("rest"));
        }

        [Fact]
        public void Set_ContentEquals()
        {
            GHMacroSet a = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest);
            GHMacroSet b = new GHMacroSet(new GHMacro[] { MacroTestData.KickWest });
            Assert.True(a.ContentEquals(b));
            Assert.False(a.ContentEquals(GHMacroSet.BuiltInOnly));
            Assert.False(a.ContentEquals(null));
            Assert.False(a.ContentEquals(b.With(MacroTestData.Make("3f2a9c01", "Kick west", Do("kick", 2)))));
            Assert.False(a.ContentEquals(b.With(MacroTestData.Make("3f2a9c01", "Other", Do("kick"), Dir(GHMacroDirection.W)))));
        }

        [Fact]
        public void Set_CurrentIsNeverNull()
        {
            GHMacroSet saved = GHMacroSet.Current;
            try
            {
                GHMacroSet set = GHMacroSet.BuiltInOnly.With(MacroTestData.KickWest);
                GHMacroSet.Current = set;
                Assert.Same(set, GHMacroSet.Current);
                GHMacroSet.Current = null;
                Assert.Same(GHMacroSet.BuiltInOnly, GHMacroSet.Current);
            }
            finally
            {
                GHMacroSet.Current = saved;
            }
        }
    }
}
