using UnityEngine;

public class PlayerState_FireGrenade : PlayerState_Base
{
    public PlayerState_FireGrenade(PlayerController player, Animator animator) : base(player, animator)
    {
    }

    public override void OnEnter()
    {
        player.HandleOnFireGrenade();
    }
}
