using System;
using System.Globalization;

namespace BetterSupermarketTogether;

// Only the bound NPC's active star multipliers and level fields change. Native XP stays
// monotonic, so existing one-cycle orders still need a real increase to complete.
internal sealed partial class CompanionTrainingSession
{
    private NPC_Info _employee;
    private CompanionTraining _book;
    private int _index=-1;
    private readonly int[] _baseStars=new int[7],_baseLevels=new int[7],_last=new int[7],
        _shownStars=new int[7],_shownLevels=new int[7];

    internal static int Raw(NPC_Info e,int i)=>i switch
    {
        0=>e.cashierExperience,
        1=>e.restockerExperience,
        2=>e.storageExperience,
        3=>e.securityExperience,
        4=>e.technicianExperience,
        5=>e.orderingExperience,
        6=>e.manufacturingExperience,_=>0
    };
    internal static int Stars(NPC_Info e,int i)=>i switch
    {
        0=>e.cashierValue,
        1=>e.restockerValue,
        2=>e.storageValue,
        3=>e.securityValue,
        4=>e.technicianValue,
        5=>e.orderingValue,
        6=>e.manufacturingValue,_=>0
    };
    internal static int Level(NPC_Info e,int i)=>i switch
    {
        0=>e.cashierLevel,
        1=>e.restockerLevel,
        2=>e.storageLevel,
        3=>e.securityLevel,
        4=>e.technicianLevel,
        5=>e.orderingLevel,
        6=>e.manufacturingLevel,_=>0
    };
    private static void SetStars(NPC_Info e,int i,int value)
    {
        switch(i)
        {
            case 0:e.cashierValue=value;break;
            case 1:e.restockerValue=value;break;
            case 2:e.storageValue=value;break;
            case 3:e.securityValue=value;break;
            case 4:e.technicianValue=value;break;
            case 5:e.orderingValue=value;break;
            case 6:e.manufacturingValue=value;break;
        }
    }
    private static void SetLevel(NPC_Info e,int i,int value)
    {
        RefreshSpeed(e,i+1,Level(e,i),value);
        switch(i)
        {
            case 0:e.cashierLevel=value;break;
            case 1:e.restockerLevel=value;break;
            case 2:e.storageLevel=value;break;
            case 3:e.securityLevel=value;break;
            case 4:e.technicianLevel=value;break;
            case 5:e.orderingLevel=value;break;
            case 6:e.manufacturingLevel=value;break;
        }
    }
    internal bool Matches(NPC_Info e,int index)=>e!=null && _employee==e && _index==index;
    internal static bool ValidSlot(NPC_Manager manager,NPC_Info employee,int index)=>
        manager!=null && manager.isServer && manager.initialEmployeesSpawnIsFinished &&
        employee!=null && employee.isEmployee && !employee.employeeDismissed && index>=0 &&
        manager.employeesArray!=null && index<manager.employeesArray.Length &&
        manager.employeesArray[index]!=null && manager.employeesArray[index].GetComponent<NPC_Info>()==employee &&
        manager.hiredEmployeesData!=null && index<manager.hiredEmployeesData.Length &&
        !string.IsNullOrWhiteSpace(manager.hiredEmployeesData[index]);

    internal void Detach()
    {
        var e=_employee;
        if(e!=null)
        {
            for(int i=0;i<7;i++)
            {
                if(Stars(e,i)==_shownStars[i])SetStars(e,i,_baseStars[i]);
                if(Level(e,i)==_shownLevels[i])SetLevel(e,i,_baseLevels[i]);
            }
        }
        _employee=null;_book=null;_index=-1;
    }
    internal void Bind(NPC_Info e,int index,CompanionTraining book)
    {
        if(Matches(e,index) && _book==book)return;
        Detach();
        if(e==null || e.employeeDismissed || !e.isEmployee || book==null || index<0)return;
        _employee=e;_book=book;_index=index;
        for(int i=0;i<7;i++)
        {
            _baseStars[i]=_shownStars[i]=Stars(e,i);
            _baseLevels[i]=_shownLevels[i]=Level(e,i);
            _last[i]=Raw(e,i);
        }
        Apply();
    }
    internal void Sample(int day,bool credit)
    {
        if(_employee==null)return;
        for(int i=0;i<7;i++)
        {
            int xp=Raw(_employee,i);
            if(credit && _last[i]>=0)_book.Worked(day,i,(long)xp-_last[i]);
            _last[i]=xp;
        }
    }
    internal void Apply()
    {
        var e=_employee;
        if(e==null || _book==null)return;
        for(int i=0;i<7;i++)
        {
            if(Stars(e,i)!=_shownStars[i])_baseStars[i]=Stars(e,i);
            if(Level(e,i)!=_shownLevels[i])_baseLevels[i]=Level(e,i);
            _shownStars[i]=_book.Stars[i]<CompanionTraining.StarCost?_baseStars[i]:_book.EffectiveStars(i,_baseStars[i]);
            _shownLevels[i]=_book.Bonus[i]==0?_baseLevels[i]:_book.Level(i,Raw(e,i));
            if(Stars(e,i)!=_shownStars[i])SetStars(e,i,_shownStars[i]);
            if(Level(e,i)!=_shownLevels[i])SetLevel(e,i,_shownLevels[i]);
        }
    }

    // Supply a derived record to the three employee panels only. Never change the
    // saved array, salary, name, hat, or the applicant records.
    internal string PanelRow(NPC_Manager manager,string[] rows,int index)
    {
        if(rows==null || index<0 || index>=rows.Length)return "";
        string original=rows[index];
        if(_book==null || _index!=index || !ValidSlot(manager,_employee,index) ||
           !ReferenceEquals(rows,manager.hiredEmployeesData) || string.IsNullOrEmpty(original))return original;
        var parts=original.Split('|');
        if(parts.Length!=18)return original;
        for(int i=0;i<7;i++)
        {
            parts[2+i]=Stars(_employee,i).ToString(CultureInfo.InvariantCulture);
            parts[11+i]=_book.EffectiveXp(i,Raw(_employee,i)).ToString(CultureInfo.InvariantCulture);
        }
        return string.Join("|",parts);
    }
}
