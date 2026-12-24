$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw "$PSScriptRoot/../../Project/Scripts/Gameplay/Scene/Battle/BattleRoom/TimeLine/BattleMonsterTurnPlanner.Movement.cs"
$core = $source.Substring($source.IndexOf('private sealed class VespaRoute'))
$core = $core.Substring(0,$core.IndexOf('private void ReserveVespaGroup'))
$loop = $source.Substring($source.IndexOf('var directions = new[] { Vector2Int.left'))
$loop = $loop.Substring(0,$loop.IndexOf('var actions = new Stack')).Replace('if (routes.Count == 0) return;', 'if (routes.Count == 0) throw new Exception("No routes");')
Add-Type @"
using System;
using System.Collections.Generic;
using Mathf = System.Math;
public record struct Vector2Int(int x, int y) {
    public static Vector2Int zero => default;
    public static Vector2Int left => new(-1,0);
    public static Vector2Int right => new(1,0);
    public static Vector2Int operator +(Vector2Int a,Vector2Int b)=>new(a.x+b.x,a.y+b.y);
    public static Vector2Int operator -(Vector2Int a,Vector2Int b)=>new(a.x-b.x,a.y-b.y);
}
public class VespaTest {
    class MonsterUnit {
        public Vector2Int MainGridIndex;
        public bool RuntimeData;
        public MonsterUnit(int x,int y,bool locked=false){MainGridIndex=new(x,y);RuntimeData=locked;}
    }

    bool Immobilized(MonsterUnit u)=>u.RuntimeData;
    int GetMonsterMinimumSlotIndex()=>0;
    bool IsSlotAvailableForMonster(bool u,int s,int p)=>s!=busy;
    int busy=-1, SlotCount=5;
    bool CanPlanEmptyMonsterSlot(int s, params int[] c)=>true;
    HashSet<Vector2Int> Targets=new(), Damageable=new(), walls=new();
    HashSet<Vector2Int> ProjectSlot(int s,int p,List<MonsterUnit> g,Dictionary<MonsterUnit,Vector2Int> d) {
        var cells=new HashSet<Vector2Int>(walls);
        if(s<=busy) cells.Add(new(2,1));
        return cells;
    }
    Vector2Int IndexToCoord(Vector2Int c)=>c;
    bool IsValidCoord(Vector2Int c)=>c.x>=0 && c.x<7 && c.y>=0 && c.y<3;
    class BattleRandom {public static int Range(int a,int b)=>a;}
    $core
    void Check(int expected, params MonsterUnit[] input) {
        var group=new List<MonsterUnit>(input);
        var timelineController=this; var occupancy=this; var gridManager=this;
        int move=1,attack=2,reach=6,plans=0;
        Vector2Int[] steps={new(0,1),new(0,-1),new(1,0),new(-1,0),new(0,2),new(0,-2),new(2,0),new(-2,0)};
        $loop
        int hits=Array.FindAll(winner.Moves,m=>m==3).Length;
        if(hits!=expected)throw new Exception("Expected "+expected+" got "+hits);
    }
    public void Run() {
        Targets.Add(new(3,1));
        Check(2,new MonsterUnit(0,1),new MonsterUnit(6,1));
        Check(2,new MonsterUnit(0,0),new MonsterUnit(6,2));
        Check(1,new MonsterUnit(0,1),new MonsterUnit(1,1));
        Check(0,new MonsterUnit(0,1),new MonsterUnit(1,1,true));
        Damageable.Add(new(2,1));
        SlotCount=1;
        Check(0,new MonsterUnit(0,1));
        Damageable.Clear();
        SlotCount=5;
        busy=0;
        Check(1,new MonsterUnit(0,1));
        busy=-1;
        walls.Add(new(2,1));
        Targets.Add(new(4,0));
        Check(1,new MonsterUnit(0,1));
    }
}
"@
[VespaTest]::new().Run()
'Vespa joint planning checks passed'

