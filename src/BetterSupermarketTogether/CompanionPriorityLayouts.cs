using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BetterSupermarketTogether;

// Employee duty presets: the clayouts.es3 slots behind the native employee panel.
// Reads and writes the same file with Easy Save 3 and applies a slot through the same
// NPC_Manager command the vanilla Load button uses, so network mirrors and UI stay in sync.
internal static class CompanionPriorityLayouts
{
    internal const int Slots = 20;
    private static string FilePath => Application.persistentDataPath + "/clayouts.es3";
    private static NPC_Manager Manager => NPC_Manager.Instance;

    private static bool Hired(int index)
    {
        var data = Manager?.hiredEmployeesData;
        return data == null || (index >= 0 && index < data.Length && !string.IsNullOrEmpty(data[index]));
    }

    private static bool HostReady(bool needHired)
    {
        if (!BetterSupermarketPlugin.EnablePlugin || !BetterSupermarketPlugin.IsHost || Manager == null ||
            !Manager.isServer || !Manager.initialEmployeesSpawnIsFinished) return false;
        if (needHired && (Manager.numberOfHiredEmployees == 0 || Manager.priorityArray == null)) return false;
        return true;
    }

    private static JArray Counts(int[] roles)
    {
        var counts = new int[CompanionProtocol.Roles.Length];
        if (roles != null)
            for (int i = 0; i < roles.Length; i++)
                if (Hired(i) && roles[i] >= 0 && roles[i] < counts.Length) counts[roles[i]]++;
        return new JArray(counts);
    }

    private static string Describe(int[] roles)
    {
        var counts = Counts(roles);
        var parts = new List<string>();
        for (int role = 0; role < CompanionProtocol.RoleLabels.Length; role++)
        {
            int n = (int)counts[role];
            if (n > 0) parts.Add(CompanionProtocol.RoleLabels[role] + " " + n);
        }
        return parts.Count == 0 ? "（沒有員工）" : string.Join("、", parts);
    }

    private static int[] ReadLayout(int slot)
    {
        if (slot < 0 || slot >= Slots) return null;
        string path = FilePath;
        if (!ES3.FileExists(path)) return null;
        string key = "Layout" + slot;
        if (!ES3.KeyExists(key, path)) return null;
        var roles = ES3.Load<int[]>(key, path);
        if (roles == null) return null;
        foreach (int role in roles)
            if (role < 0 || role >= CompanionProtocol.Roles.Length) return null;
        return roles;
    }

    internal static JObject List()
    {
        var employees = new JArray();
        if (Manager?.employeesArray != null)
        {
            for (int i = 0; i < Manager.employeesArray.Length; i++)
            {
                var obj = Manager.employeesArray[i];
                var info = obj != null ? obj.GetComponent<NPC_Info>() : null;
                if (info == null || !info.isEmployee || info.employeeDismissed) continue;
                int role = info.taskPriority;
                employees.Add(new JObject
                {
                    ["employee_number"] = i + 1,
                    ["name"] = CompanionProtocol.Limit(info.NPCName, 80),
                    ["role"] = role >= 0 && role < CompanionProtocol.Roles.Length ? CompanionProtocol.Roles[role] : "unknown",
                    ["role_label"] = role >= 0 && role < CompanionProtocol.RoleLabels.Length ? CompanionProtocol.RoleLabels[role] : "",
                    ["bound_companion"] = BetterSupermarketPlugin.Instance?.Companion?.BoundEmployee == info
                });
            }
        }
        var saved = new JArray();
        for (int slot = 0; slot < Slots; slot++)
        {
            int[] roles;
            try { roles = ReadLayout(slot); }
            catch (Exception) { roles = null; }
            if (roles == null) continue;
            int hiredLength = Manager?.hiredEmployeesData?.Length ?? roles.Length;
            var byNumber = new JArray();
            for (int i = 0; i < roles.Length && i < hiredLength; i++)
                if (Hired(i)) byNumber.Add(roles[i]);
            saved.Add(new JObject
            {
                ["slot"] = slot,
                ["counts"] = Counts(roles),
                ["roles"] = byNumber
            });
        }
        return new JObject
        {
            ["slots"] = Slots,
            ["role_order"] = new JArray(CompanionProtocol.Roles),
            ["role_labels"] = new JArray(CompanionProtocol.RoleLabels),
            ["employees"] = employees,
            ["saved_layouts"] = saved,
            ["hint"] = "saved_layouts.counts follows role_order; roles lists one role index per hired employee in UI order. load replaces every hired employee at once (native preset behavior) and cancels current tasks. save stores the current native priority array; list and save read clayouts.es3 under Application.persistentDataPath."
        };
    }

    internal static string Load(int slot)
    {
        if (!HostReady(true)) return "優先設定只能在房主的主機模式、員工已生成後套用；沒有變更任何員工職責。";
        int[] roles;
        try { roles = ReadLayout(slot); }
        catch (Exception) { return "讀取 clayouts.es3 失敗，沒有變更任何員工職責。"; }
        if (roles == null) return "第 " + slot + " 格沒有可用的優先設定，沒有變更任何員工職責。";
        int count = Math.Min(roles.Length, Manager.priorityArray.Length);
        Manager.CmdLoadPrioritiesLayout(roles);
        string tail = roles.Length < Manager.priorityArray.Length
            ? "第 " + slot + " 格只有前 " + count + " 名員工的設定，其餘員工維持原職；套用的員工原本工作會中斷。"
            : "全體在職員工已立即換職責，原本的工作會中斷。";
        return "已套用第 " + slot + " 格優先設定（" + Describe(roles) + "）。" + tail;
    }

    internal static string Save(int slot)
    {
        if (slot < 0 || slot >= Slots) return "格號必須在 0 到 " + (Slots - 1) + " 之間，沒有儲存。";
        if (!HostReady(true)) return "只有房主的主機模式、員工已生成後才能儲存優先設定，沒有儲存。";
        bool any = false;
        if (Manager.hiredEmployeesData != null)
            for (int i = 0; i < Manager.hiredEmployeesData.Length; i++)
                if (!string.IsNullOrEmpty(Manager.hiredEmployeesData[i])) { any = true; break; }
        string saved;
        if (!any) return "目前沒有員工可儲存，沒有儲存。";
        try
        {
            var roles=CompanionDispatchSave.ReadRoles(Manager);
            ES3.Save("Layout" + slot, roles, FilePath);
            saved=Describe(roles);
            var ui = Manager.GetComponent<EmployeesDataGeneration>();
            if (ui != null) ui.SetSaveAndLoadPriorityButtons();
        }
        catch (Exception) { return "儲存 clayouts.es3 失敗，未確認寫入。"; }
        return "已把目前職責分配存到第 " + slot + " 格（" + saved + "）。";
    }

    internal static string SetAll(string role)
    {
        int index = Array.IndexOf(CompanionProtocol.Roles, role);
        if (index < 0) return "未知職責：" + role + "，沒有變更任何員工職責。";
        if (!HostReady(true)) return "只有房主的主機模式、員工已生成後才能更改全部員工的職責，沒有變更任何員工職責。";
        Manager.CmdChangeAllEmployeePriorities(index);
        return "已把全部在職員工設為「" + CompanionProtocol.RoleLabels[index] + "」，原本的工作會中斷。";
    }
}
