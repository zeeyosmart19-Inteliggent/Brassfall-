namespace Brassfall.AI
{
    public enum BotLevel { Recruit, Regular, Veteran, Elite }

    /// <summary>What separates an easy bot from a hard one. Health and damage are never changed.</summary>
    public sealed class BotSkill
    {
        /// <summary>Seconds before a seen enemy is noticed; degrees of aim error at first and once settled; seconds to settle.</summary>
        public float Reaction, FirstError, SteadyError, Settle, TurnSpeed, ViewAngle, Hearing, RecoilControl, CalloutDelay, Teamwork, GrenadeChance, HeadChance;
        public static BotSkill Of(BotLevel l) => l switch
        {
            BotLevel.Recruit => new BotSkill { Reaction = 0.62f, FirstError = 7.5f, SteadyError = 2.3f, Settle = 1.1f, TurnSpeed = 210f, ViewAngle = 95f, Hearing = 0.55f, RecoilControl = 0.25f, CalloutDelay = 2.5f, Teamwork = 0.2f, GrenadeChance = 0.10f, HeadChance = 0.03f },
            BotLevel.Regular => new BotSkill { Reaction = 0.42f, FirstError = 5.2f, SteadyError = 1.35f, Settle = 0.75f, TurnSpeed = 320f, ViewAngle = 105f, Hearing = 0.8f, RecoilControl = 0.5f, CalloutDelay = 1.4f, Teamwork = 0.5f, GrenadeChance = 0.22f, HeadChance = 0.10f },
            BotLevel.Veteran => new BotSkill { Reaction = 0.29f, FirstError = 3.6f, SteadyError = 0.80f, Settle = 0.5f, TurnSpeed = 460f, ViewAngle = 112f, Hearing = 1f, RecoilControl = 0.72f, CalloutDelay = 0.8f, Teamwork = 0.75f, GrenadeChance = 0.35f, HeadChance = 0.2f },
            _ => new BotSkill { Reaction = 0.20f, FirstError = 2.4f, SteadyError = 0.45f, Settle = 0.34f, TurnSpeed = 620f, ViewAngle = 118f, Hearing = 1.1f, RecoilControl = 0.88f, CalloutDelay = 0.45f, Teamwork = 1f, GrenadeChance = 0.45f, HeadChance = 0.34f },
        };
    }
}
