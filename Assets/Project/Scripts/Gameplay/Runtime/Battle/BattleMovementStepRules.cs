using System;
using System.Collections.Generic;
using UnityEngine;
namespace Relic.Gameplay.Battle
{
    public static class BattleMovementStepRules
    {
        public static IEnumerable<Vector2Int> AxisSteps(Vector2Int offset,bool horizontalFirst)
        {
            for(int axis=0;axis<2;axis++)
            {
                bool horizontal=axis==0 ? horizontalFirst : !horizontalFirst;
                int amount=horizontal ? offset.x : offset.y;
                for(long i=0;i<Math.Abs((long)amount);i++)
                    yield return horizontal ? new Vector2Int(Math.Sign(amount),0) : new Vector2Int(0,Math.Sign(amount));
            }
        }
    }
}
