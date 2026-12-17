using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private static readonly string[] HabitKeys={"morning_tidy","shift_alerts","closing_report"};
    private readonly Dictionary<string,string> _habits=new Dictionary<string,string>();
    private readonly Dictionary<string,int> _lastUsed=new Dictionary<string,int>();
    private int _alertsDay=-1,_mutedDay=-1;
    private float _tidyRetry;
    private int[] _frequent=Array.Empty<int>();
    private bool FreshHabits=>_harness.Polling && Time.unscaledTime-_routineAt<15;
    private bool DailyAlerts=>GameData.Instance!=null && _alertsDay==GameData.Instance.gameDay &&
        _mutedDay!=_alertsDay && _habits.ContainsKey("shift_alerts") && FreshHabits;
    private bool _monitor;
    internal bool Monitoring=>_monitor || DailyAlerts;
    internal string Favorite
    {
        get
        {
            if(!FreshHabits || _frequent.Length==0)return null;
            int id=WorkWorld.FrequentInStock(_frequent);
            return id>=0?id.ToString():null;
        }
    }
    private void ForgetProfile()
    {
        _habits.Clear();_lastUsed.Clear();_frequent=Array.Empty<int>();
        WorkWorld.Average.Clear();_alertsDay=_mutedDay=-1;_tidyRetry=0;_monitor=false;
    }
    private void ApplyProfile(JObject result)
    {
        if((bool?)result["memory_saved"]!=true){_routineAt=-100;WorkWorld.Average.Clear();return;}
        var habits=result["habits"] as JObject;
        foreach(string key in HabitKeys)
        {
            var data=habits?[key] as JObject;
            string id=(string)data?["id"];
            if(!Guid.TryParse(id,out _)){_habits.Remove(key);_lastUsed.Remove(key);continue;}
            if(!_habits.TryGetValue(key,out var old) || old!=id)
            {
                _habits[key]=id;_lastUsed[key]=-1;
                if(key=="shift_alerts")_mutedDay=-1;
            }
            _lastUsed[key]=Math.Max(_lastUsed[key],(int?)data["last_day"]??-1);
        }
        _frequent=(result["frequent"] as JArray??new JArray()).OfType<JObject>()
            .Select(x=>(int?)x["product"]??-1).Where(x=>x>=0 && x<=99999).Take(3).ToArray();
        WorkWorld.Average.Clear();
        if(result["sales_average"] is JObject sales)
            foreach(var pair in sales.Properties().Take(4096))
                if(int.TryParse(pair.Name,out int id) && id>=0 && pair.Value.Type==JTokenType.Integer &&
                    (long)pair.Value>0 && (long)pair.Value<=1000000)WorkWorld.Average[id]=(int)pair.Value;
    }
    private JObject Receipts()
    {
        var data=new JObject();
        foreach(var kv in _habits)data[kv.Key]=new JObject{["id"]=kv.Value,["day"]=_lastUsed[kv.Key]};
        return data;
    }
    private void CheckHabits(GameData game,float now)
    {
        if(!FreshHabits)return;
        int day=game.gameDay;
        bool Due(string key)=>_lastUsed.TryGetValue(key,out int last) && last<day;
        void Ack(string key){_lastUsed[key]=day;_nextHarnessState=0;}
        if(game.isSupermarketOpen && _habits.ContainsKey("shift_alerts"))
        {
            _alertsDay=day;
            if(Due("shift_alerts"))Ack("shift_alerts");
        }
        if(AfterClosing && Due("closing_report") && _closeReported!=day)
        {
            ClosingSummary(day,WorkWorld.DailyReport(false,out _,out _,out _));
            Ack("closing_report");
        }
        if(!Due("morning_tidy") || now<_tidyRetry || game.isSupermarketOpen || AfterClosing ||
            _plan.Owns || _assistantMode || _riceBreak.Active || !WorkWorld.Safe || SettingsPanelUI.PanelOpen ||
            _avatar.ReactingToVisit || _bound.equippedItem!=0)return;
        _tidyRetry=now+30;
        var route=WorkWorld.Route(_bound.transform.position,true,null,false);
        if(route.Count==0)return;
        QueuePlan(route,true);
        if(_plan.Phase!=CompanionPlanPhase.Failed)Ack("morning_tidy");
    }
    private void ClosingSummary(int day,ModText.Message summary)
    {
        _closeReported=day;
        CompanionGameChat.Notice(SpeakerName,summary.ToString());
        CompanionGameChat.Notice(SpeakerName,Report(true).Notice.ToString());
    }
}

internal sealed partial class CompanionWorkWorld
{
    internal readonly Dictionary<int,int> Average=new Dictionary<int,int>();
    internal Action<int> PickupObserved;
    internal int FrequentInStock(IEnumerable<int> items)
    {
        var stock=Stock();
        foreach(int product in items)if(stock.ContainsKey(product) && BoxSize(product)>0)return product;
        return -1;
    }
}
