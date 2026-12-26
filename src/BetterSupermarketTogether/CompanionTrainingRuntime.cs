using System;
using System.Text;
using UnityEngine;

namespace BetterSupermarketTogether;

internal sealed partial class DeepSeekCompanion
{
    private readonly CompanionTrainingSession _training=new();
    private float _trainingSaveAt;
    private bool TrainingReady=>BetterSupermarketPlugin.EnablePlugin && BetterSupermarketPlugin.IsHost &&
        _memory!=null && GameData.Instance!=null && CompanionTrainingSession.ValidSlot(NPC_Manager.Instance,_bound,BoundIndex);

    internal string TrainingSummary
    {
        get
        {
            if(!TrainingReady || !_training.Matches(_bound,BoundIndex))return ModText.Get("員工目前不可用。");
            var book=_memory.Training;
            int tier=CompanionTraining.Tier(_memory.Growth.Days);
            var text=new StringBuilder(ModText.Format("專屬養成 · 每日 {0}% 級 · 實戰加成 {1}%",20+5*tier,50+10*tier));
            for(int i=0;i<7;i++)
            {
                int stars=CompanionTrainingSession.Stars(_bound,i);
                var progress=stars>=10?ModText.Get("滿星"):ModText.Format("下顆星 {0}/7",book.Stars[i]%7);
                text.Append('\n').Append(ModText.Format("{0} Lv.{1} · ★{2} · {3} · 實戰 {4} · 觀摩 {5}",
                    ModText.Get(CompanionProtocol.RoleLabels[i+1]),CompanionTrainingSession.Level(_bound,i),stars,
                    progress,book.Practice[i],book.Observed[i]));
            }
            return text.ToString();
        }
    }

    private void ObserveWork(int role)
    {
        if(!TrainingReady || !_training.Matches(_bound,BoundIndex) || NPC_Manager.Instance.employeesOnRiot)return;
        var game=GameData.Instance;
        if(game.isSupermarketOpen && game.timeOfDay>=0 && game.timeOfDay<22.5f)
            _memory.Training.Observe(game.gameDay,role);
    }
    private void TrainingTick()
    {
        if(!TrainingReady){_training.Detach();return;}
        var book=_memory.Training;
        var game=GameData.Instance;
        int day=game.gameDay;
        bool open=game.isSupermarketOpen && game.timeOfDay>=0 && game.timeOfDay<22.5f && !NPC_Manager.Instance.employeesOnRiot;
        bool closed=!game.isSupermarketOpen && game.timeOfDay>=22.5f;
        bool settled=day>book.PendingDay && book.Settle(book.PendingDay);
        _training.Bind(_bound,BoundIndex,book);
        var growth=_memory.Growth;
        bool attended=growth.Today?.Day==day;
        if(open || attended)book.Begin(day);
        if(attended)book.Qualify(day,growth.Days);
        _training.Sample(day,open || closed && attended);
        if(closed && attended)settled|=book.Settle(day);
        if(settled)
        {
            _training.Apply();
            _status="今日七項能力已結算，可在 F7 查看金星進度。";
            _nextHarnessState=0;
        }
        if(settled || book.Dirty && Time.time>=_trainingSaveAt)
        {
            Persist();_trainingSaveAt=Time.time+30;
        }
    }
    internal void BeforeEmployeeSave()
    {
        try
        {
            if(TrainingReady && _training.Matches(_bound,BoundIndex))
            {
                TrainingTick();
                if(_memory.Training.Dirty)Persist();
            }
        }
        finally{_training.Detach();}
    }
    internal void AfterEmployeeSave()
    {
        if(TrainingReady)_training.Bind(_bound,BoundIndex,_memory.Training);
    }
    internal string ReadTrainingRow(string[] rows,int index)
    {
        if(!TrainingReady || index!=BoundIndex || !_training.Matches(_bound,index))return rows[index];
        return _training.PanelRow(NPC_Manager.Instance,rows,index);
    }
}
