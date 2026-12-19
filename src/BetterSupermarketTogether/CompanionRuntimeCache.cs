using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace BetterSupermarketTogether;

// Keep a stable S-number for live shelves without keeping destroyed Unity wrappers
// for the lifetime of the shop. Object reference identity also avoids Unity ID reuse.
internal sealed class ShelfRegistry<T> : IEqualityComparer<T> where T : class
{
    private readonly Dictionary<T,string> _ids;
    private readonly List<T> _removed=new List<T>();
    private int _next=1;
    internal int Count => _ids.Count;
    internal ShelfRegistry() { _ids=new Dictionary<T,string>(this); }
    bool IEqualityComparer<T>.Equals(T a,T b)=>ReferenceEquals(a,b);
    int IEqualityComparer<T>.GetHashCode(T value)=>RuntimeHelpers.GetHashCode(value);

    internal string Id(T shelf)
    {
        if(!_ids.TryGetValue(shelf,out string value))
        {
            value="S"+_next++;
            _ids.Add(shelf,value);
        }
        return value;
    }

    internal T Find(string id)
    {
        if(id!=null)foreach(var pair in _ids)if(pair.Value==id)return pair.Key;
        return null;
    }

    internal int Prune(Predicate<T> destroyed)
    {
        foreach(var shelf in _ids.Keys)if(destroyed(shelf))_removed.Add(shelf);
        int count=_removed.Count;
        foreach(var shelf in _removed)_ids.Remove(shelf);
        _removed.Clear();
        return count;
    }

    internal void Reset(){_ids.Clear();_removed.Clear();_next=1;}
}

// The native employee record is immutable until the game supplies a new string.
// Retain only the last parsed record, never a history of changes.
internal sealed class EmployeeRecordCache
{
    private string _record, _prefab;
    internal string Prefab(string record)
    {
        if(record==_record)return _prefab;
        _record=record;
        _prefab=null;
        if(string.IsNullOrEmpty(record))return null;
        int first=record.IndexOf('|');
        if(first<=0)return null;
        int pos=first;
        for(int i=1;i<9;i++)
        {
            pos=record.IndexOf('|',pos+1);
            if(pos<0)return null;
        }
        string prefab=record.Substring(0,first);
        if(!string.IsNullOrWhiteSpace(prefab))_prefab=prefab;
        return _prefab;
    }
    internal void Reset(){_record=_prefab=null;}
}
