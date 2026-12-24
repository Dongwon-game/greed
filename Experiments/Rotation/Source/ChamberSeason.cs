using System;
using Result = GreedLast.GreedLastJudgementResult;

namespace GreedChamber
{
    // Bound once, before the first gate. Keep the scoring logic usable by the standalone audit.
    internal sealed partial class Expedition
    {
        public int Period { get; private set; } = -1;
        public int Clean { get; private set; }
        public int SeasonBonus { get; private set; }
        public bool ShieldedHit => Period >= 0 && Period % 2 == 0 && Miss == 3;

        public void EnterPeriod(int period)
        {
            if (!infinite || Period >= 0 || period < 0 || Exact + Good + Miss != 0)
                throw new InvalidOperationException("Invalid endless period start");
            Period = period;
        }

        void SeasonMiss()
        {
            Clean = SeasonBonus = 0;
        }

        int ApplySeason(Result result)
        {
            SeasonBonus = 0;
            if (Period < 0) return 0;
            if (result == Result.Good || result == Result.Success) Clean++;
            if (Period % 2 == 1 && Clean >= 5) SeasonBonus = 12;
            return SeasonBonus;
        }
    }
}
