using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerInput))]
public class InGameInputHandler : SingletonBehaviour<InGameInputHandler>
{
    public event UnityAction<Vector2> OnMove;
    public bool IsSlowMoving { get; private set; }
    public event UnityAction OnUseBomb;
    public event UnityAction OnPause;
    public event UnityAction<Vector2> OnSwipe;

    [SerializeField] private UnityEvent<bool> IsMoving;
    
    public void InvokeOnMove(InputAction.CallbackContext context)
    {
        var move = context.ReadValue<Vector2>();
        if (move.magnitude < GameManager.Instance.GameSettings.EffectiveStickThreshold)
        {
            move = Vector2.zero;
        }
        OnMove?.Invoke(move);
        IsMoving.Invoke(move.sqrMagnitude > 1e-2f);
    }

    public void InvokeOnUseBomb()
    {
        OnUseBomb?.Invoke();
    }
    
    public void InvokeOnUseBomb(InputAction.CallbackContext callback)
    {
        if (callback.started)
        {
            OnUseBomb?.Invoke();
        }
    }

    /// <summary>Esc 액션 (일시 정지 열기·뒤로·닫기)</summary>
    public void InvokeOnPause(InputAction.CallbackContext callback)
    {
        if (callback.started)
        {
            OnPause?.Invoke();
        }
    }

    public void ChangeSlowMoveState(bool hold) => IsSlowMoving = hold;

    public void ChangeSlowMoveState(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            IsSlowMoving = true;
        }
        else if (context.canceled)
        {
            IsSlowMoving = false;
        }
    }

    public void Swipe(Vector2 swipe) => OnSwipe?.Invoke(swipe);

    public void KillCommand(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            var p = GameObject.Find("Player").GetComponent<PlayerController>();
            p.AddHP(-1000);
            p.Hit();
        }
    }
}
