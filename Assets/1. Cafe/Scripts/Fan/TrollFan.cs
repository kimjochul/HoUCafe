using UnityEngine;

public class TrollFan : FanBase
{
    public override void LeaveChair()
    {
        base.LeaveChair();
        
        if (assignedChair != null) 
            assignedChair.BreakChair();
    }
}