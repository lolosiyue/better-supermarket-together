using System;
using System.Collections.Generic;

namespace BetterSupermarketTogether;

// Uses native priority indices. Candidate eligibility and the final handoff are checked in the game.
internal sealed class CompanionDispatchPolicy
{
    internal const int Limit=2, Seconds=90;
    internal const int Checkout=1, Stock=2, Storage=3, Security=4, Repair=5, Orders=6, Production=7;
    internal static readonly int[] Priorities={Checkout,Repair,Orders,Production,Stock,Storage};
    internal sealed class Demand
    {
        internal readonly int[] Staff=new int[8];
        internal int Customers,FreeTills,Broken,Parcels,ProductionJobs,EmptyRows,Boxes;
        internal readonly HashSet<int> EmptyProducts=new();
        internal bool UnattendedTill,UnattendedBoxes,CoverTill,EarlyCheckout,EarlyStock,EarlyOrders;
        internal bool Needs(int role)=>Normal(role) || Early(role);
        internal bool Early(int role)=>role switch
        {
            Checkout=>FreeTills>0 && (UnattendedTill && Customers>=2 || CoverTill && Customers>=2 || EarlyCheckout && Customers>=Math.Max(3,Staff[Checkout]*2-1)),
            Storage=>UnattendedBoxes && Boxes>0,
            Stock=>EarlyStock && EmptyRows>=Math.Max(1,Staff[Stock]),
            Orders=>EarlyOrders && Parcels>=Math.Max(1,Staff[Orders]),
            _=>false
        };
        internal bool Normal(int role) => role switch
        {
            Checkout => FreeTills>0 && Customers>=Math.Max(4,Staff[Checkout]*2),
            Repair => Broken>Staff[Repair],
            Orders => Parcels>Staff[Orders],
            Production => ProductionJobs>0,
            Stock => EmptyRows>Staff[Stock],
            Storage => Boxes>=Math.Max(3,Staff[Storage]*3),
            _ => false
        };
        // A job may disappear from the waiting queue as soon as someone takes it.
        internal bool Clear(int role) => role switch
        {
            Checkout => Customers<=1,
            Repair => Broken==0,
            Orders => Parcels==0,
            Production => ProductionJobs==0,
            Stock => EmptyRows==0,
            Storage => Boxes==0,
            _ => true
        };
        internal bool CanLend(int role)
        {
            if(role==0)return true;
            if(role<1 || role>=Staff.Length || Staff[role]<2 || role==Checkout)return false;
            return role switch
            {
                Security => true,
                Stock => EmptyRows==0,
                Storage => Boxes==0,
                Repair => Broken==0,
                Orders => Parcels==0,
                Production => ProductionJobs==0,
                _ => false
            };
        }
    }
    private readonly int[] _pressure=new int[8],_quiet=new int[8];
    private readonly double[] _roleRetry=new double[8];
    private readonly Dictionary<int,double> _protectUntil=new();
    internal void Observe(Demand d)
    {
        foreach(int role in Priorities)
        {
            _pressure[role]=d.Needs(role)?Math.Min(2,_pressure[role]+1):0;
            _quiet[role]=d.Clear(role)?Math.Min(3,_quiet[role]+1):0;
        }
    }
    internal bool Relieved(int role)=>_quiet[role]>=3;
    internal bool Due(int role,double now)=>_pressure[role]>=2 && now>=_roleRetry[role];
    internal bool Available(int index,double now)=>index>=0 && (!_protectUntil.TryGetValue(index,out double until) || now>=until);
    internal void Protect(int index,double until)
    {
        if(index>=0 && (!_protectUntil.TryGetValue(index,out double old) || old<until))_protectUntil[index]=until;
    }
    internal void Assigned(int role,int index,double now)
    {
        _roleRetry[role]=now+60;
        Protect(index,now+150);
        _pressure[role]=0;
    }
    internal static int Rank(bool self,int role,int level) =>
        (role==0?40:0)+(self?15:0)+Math.Max(0,Math.Min(10,level));
    internal void ForgetPressure()
    {
        Array.Clear(_pressure,0,8);Array.Clear(_quiet,0,8);
    }
    internal void Reset()
    {
        _protectUntil.Clear();
        ForgetPressure();Array.Clear(_roleRetry,0,8);
    }
}
