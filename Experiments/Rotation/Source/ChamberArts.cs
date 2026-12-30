using Key=GreedLast.GreedLastRunChannel;

namespace GreedChamber
{
    internal sealed partial class Chamber
    {
        float powerAt=-10,powerSide=1;
        void ResetArts()
        {
            powerAt=-10;
            powerSide=1;
            hall.HideArts();
        }

        void ShowPower(Key side)
        {
            powerSide=side==Key.Left?-1:1;
            powerAt=clock;
            sound.Power(run);
        }

        // Called before judgement and before catching up after a dropped frame.
        // The follow-up flame is scheduled by the first device, not by input.
        bool ClearDevice(Gate gate)
        {
            bool tail=run.FirePending;
            float when=gate.Warning-(tail?Trial.Beat:0);
            if(Local<when || !run.TryBreak(gate,chart.Origin+gate.Center,chart.Leads(next)))return false;
            hall.Shatter(next,clock);
            next++;
            firstEvaded=false;
            sound.CancelDevice();
            if(!tail)ShowPower(gate.Answer);
            return true;
        }
    }
}
