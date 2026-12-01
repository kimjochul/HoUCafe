using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public Vector2 movement;
    public bool isInteract;
    public bool isInteracting;

    

    public void OnMove(InputAction.CallbackContext context)
    {
        if (context.performed) movement = context.ReadValue<Vector2>();
        else if (context.canceled) movement = Vector2.zero;
    }

    public void OnInteractE(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            isInteract = true;
        }
        if (context.performed)
        {
            isInteracting = true;
        }
        else if (context.canceled) 
        {
            isInteract = false;
            isInteracting = false;
        }
    }
}