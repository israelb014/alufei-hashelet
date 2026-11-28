using UnityEngine;

namespace Alufei
{
    /// What the child has to do right now: which parts glow, which motion the thumb shows, what the voice says.
    public enum Hint { None, LeftUp, LeftAny, LeftLR, RightAny, RightAim, R2Press, R2Release, L2Press, WalkLook, GasSteer, AimShoot, WalkAim }

    public struct Need
    {
        public Part parts;
        public Hint hint;
        public string say;
        public Need(Part p, Hint h, string s) { parts = p; hint = h; say = s; }
    }

    public class StageDef
    {
        public int track, index;
        public int goal;
        public float assist;       // 1 = the game does almost everything, 0 = none
        public string intro;       // spoken when the stage starts
        public Part parts;         // parts this stage teaches (glow gold at the end)
        public int Id => track * 8 + index;
        /// Size of the mirror gamepad: 0 big (split screen), 1 medium, 2 small.
        public int PadSize => index < 4 ? 0 : index < 6 ? 1 : 2;
    }

    public static class Stages
    {
        public const int Count = 24;
        public static readonly string[] TrackNames = { "הליכה", "נהיגה", "כיוון" };
        public static readonly Color[] TrackColors = { Ui.Hex("#43C463"), Ui.Hex("#FF9A2E"), Ui.Hex("#A66BFF") };
        public static readonly Color[] TrackDark = { Ui.Hex("#2E9A4A"), Ui.Hex("#E07812"), Ui.Hex("#7E48DB") };
        public static readonly Part[] TrackParts = { Part.LS | Part.RS, Part.LS | Part.R2 | Part.L2, Part.RS | Part.R2 | Part.LS };
        public static readonly string[] Icons = { "ic_walk", "ic_car", "ic_target" };

        // Voice lines. Short, warm, about the hand and never a button name.
        public const string WalkForward = "דחפו קדימה עם האגודל השמאלי";
        public const string WalkAny = "הזיזו את האגודל השמאלי לכל כיוון";
        public const string WalkPath = "לכו על השביל עם האגודל השמאלי";
        public const string WalkAround = "לכו מסביב לשיחים עם האגודל השמאלי";
        public const string Look = "סובבו עם האגודל הימני כדי להסתכל מסביב";
        public const string WalkLook = "לכו עם האגודל השמאלי. בפינות, סובבו את המבט עם האגודל הימני";
        public const string Maze = "עם שני האגודלים: אספו את כל הכוכבים, ואז לכו אל האוצר";
        public const string Steer = "הזיזו את האגודל השמאלי ימינה ושמאלה, כדי לסובב את המכונית";
        public const string StayOnRoad = "סובבו את המכונית עם האגודל השמאלי, כדי להישאר על הכביש";
        public const string Gas = "לחצו עם האצבע הימנית כדי לנסוע";
        public const string Release = "הרימו את האצבע כדי לעצור";
        public const string GasSteer = "לחצו עם האצבע הימנית, וסובבו את המכונית עם האגודל השמאלי";
        public const string Brake = "לחצו עם האצבע השמאלית כדי לעצור על הקו";
        public const string Aim = "הזיזו את האגודל הימני כדי לכוון לבלון";
        public const string Shoot = "לחצו עם האצבע הימנית כדי לפוצץ";
        public const string AimShoot = "כוונו עם האגודל הימני ולחצו עם האצבע הימנית";
        public const string AimWide = "הזיזו את האגודל הימני לכל הכיוונים, ומצאו את הבלונים";
        public const string WalkToStand = "לכו עם האגודל השמאלי אל הדוכן עם האור";
        public const string WalkAim = "לכו עם האגודל השמאלי, כוונו עם האגודל הימני, ולחצו עם האצבע הימנית";
        public static readonly string[] Praise = { "כל הכבוד!", "יופי!", "מעולה!", "איזה יופי!", "מדהים!" };

        public static readonly StageDef[] All = Make();

        static StageDef[] Make()
        {
            var a = new StageDef[Count];
            void S(int t, int i, int goal, float assist, Part parts, string intro) => a[t * 8 + i] = new StageDef { track = t, index = i, goal = goal, assist = assist, parts = parts, intro = intro };
            // walking: a cozy garden
            S(0, 0, 5, 1f, Part.LS, WalkForward);
            S(0, 1, 8, .9f, Part.LS, WalkAny);
            S(0, 2, 10, .8f, Part.LS, WalkPath);
            S(0, 3, 10, .7f, Part.LS, WalkAround);
            S(0, 4, 8, .6f, Part.RS, Look);
            S(0, 5, 10, .7f, Part.LS | Part.RS, WalkLook);
            S(0, 6, 12, .3f, Part.LS | Part.RS, WalkLook);
            S(0, 7, 12, 0f, Part.LS | Part.RS, Maze);
            // driving: a chunky toy car
            S(1, 0, 10, 1f, Part.LS, Steer);
            S(1, 1, 10, .8f, Part.LS, StayOnRoad);
            S(1, 2, 3, 1f, Part.R2, Gas);
            S(1, 3, 10, .7f, Part.LS | Part.R2, GasSteer);
            S(1, 4, 12, .45f, Part.LS | Part.R2, GasSteer);
            S(1, 5, 3, .4f, Part.LS | Part.R2 | Part.L2, GasSteer);
            S(1, 6, 12, .2f, Part.LS | Part.R2, GasSteer);
            S(1, 7, 14, 0f, Part.LS | Part.R2 | Part.L2, GasSteer);
            // aiming: a sunny fairground
            S(2, 0, 8, 1f, Part.RS, Aim);
            S(2, 1, 10, .75f, Part.RS, Aim);
            S(2, 2, 10, 1f, Part.RS | Part.R2, AimShoot);
            S(2, 3, 10, .55f, Part.RS | Part.R2, AimShoot);
            S(2, 4, 12, .45f, Part.RS | Part.R2, AimWide);
            S(2, 5, 12, .4f, Part.LS | Part.RS | Part.R2, WalkToStand);
            S(2, 6, 12, .25f, Part.LS | Part.RS | Part.R2, WalkAim);
            S(2, 7, 15, 0f, Part.LS | Part.RS | Part.R2, WalkAim);
            return a;
        }

        public static StageDef Get(int track, int index) => All[track * 8 + index];
    }
}
