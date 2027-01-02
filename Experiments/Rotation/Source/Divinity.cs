namespace GreedChamber
{
    internal enum Divinity { None, Horus, Anubis, Khepri, Ra }

    // Visual progression is reconstructed from the equipped IDs, including
    // after a seasonal replacement. Do not roll, save or award anything here.
    internal sealed partial class Expedition
    {
        static readonly Divinity[] Patron={
            Divinity.Khepri, Divinity.Khepri, Divinity.Anubis, Divinity.Anubis, Divinity.Horus, Divinity.Ra,
            Divinity.Khepri, Divinity.Horus, Divinity.Ra, Divinity.Horus, Divinity.Horus, Divinity.Ra,
            Divinity.Ra, Divinity.Khepri, Divinity.Horus, Divinity.Khepri, Divinity.Khepri, Divinity.Ra,
            Divinity.Anubis, Divinity.Anubis, Divinity.Ra, Divinity.Anubis, Divinity.Anubis, Divinity.Horus
        };
        static readonly string[] DivineNames={"","호루스","아누비스","케프리","라"};
        internal static string GodName(Divinity god)=>DivineNames[(int)god];
        internal static Divinity Affinity(int id)=>(uint)id<Patron.Length?Patron[id]:Divinity.None;
        internal static Divinity PatronOf(int first,int second,int third)
        {
            var a=Affinity(first);var b=Affinity(second);var c=Affinity(third);
            if(b==Divinity.None)return a;
            if(c==Divinity.None)return a==b?a:Divinity.None;
            if(a==b || a==c)return a;
            if(b==c)return b;
            // Three different seals evoke the fourth. This is symmetric
            // in the equipped gifts, never a preference for slot three.
            return (Divinity)(10-(int)a-(int)b-(int)c);
        }
        internal int GiftStage=>Gifts[2]>=0?3:Gifts[1]>=0?2:Gifts[0]>=0?1:0;
        internal Divinity God=>PatronOf(Gifts[0],Gifts[1],Gifts[2]);
    }
}
