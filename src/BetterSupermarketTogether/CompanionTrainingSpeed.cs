using UnityEngine.AI;

namespace BetterSupermarketTogether;

internal sealed partial class CompanionTrainingSession
{
    // Calling UpdateEmployeeStats here would reset speeds and broom visuals for every NPC.
    // Refresh only a matching vanilla speed on this specific employee.
    private static void RefreshSpeed(NPC_Info e,int role,int oldLevel,int newLevel)
    {
        if(role!=e.taskPriority || oldLevel==newLevel || role<2 || role>7)return;
        var manager=NPC_Manager.Instance;
        if(manager==null || manager.employeeParentOBJ==null || e.transform.parent!=manager.employeeParentOBJ.transform)return;
        var agent=e.GetComponent<NavMeshAgent>();
        if(agent==null)return;
        float current=agent.speed;
        float adjusted=CompanionTraining.RefreshNativeSpeed(current,role,oldLevel,newLevel,manager.extraEmployeeSpeedFactor,
            e.transform.GetSiblingIndex()+1>manager.currentHappinessLevel);
        if(adjusted!=current && !float.IsNaN(adjusted))agent.speed=adjusted;
    }
}
