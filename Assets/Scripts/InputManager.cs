using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : MonoBehaviour
{
    private PlayerInput playerInput;
    private PlayerInput.OnFootActions onFoot;

    private PlayerMovement move;
    private PlayerLook look;
    private SlingshotBandDraw bandDraw;
    private MushyHeldAimPose aimPose;
    private SlingshotFire slingshotFire;

    private void Awake()
    {
        playerInput = new PlayerInput();
        onFoot = playerInput.OnFoot;

        move = GetComponent<PlayerMovement>();
        look = GetComponent<PlayerLook>();
        bandDraw = GetComponent<SlingshotBandDraw>();
        aimPose = GetComponent<MushyHeldAimPose>();
        slingshotFire = GetComponent<SlingshotFire>();

        // Jump
        onFoot.Jump.performed += ctx => move.Jump();

        // Sprint starts when Shift is pressed
        onFoot.Sprint.performed += ctx =>
            move.SetRunning(true);

        // Sprint stops when Shift is released
        onFoot.Sprint.canceled += ctx =>
            move.SetRunning(false);
    }

    private void Update()
    {
        move.ProcessMove(
            onFoot.Movement.ReadValue<Vector2>()
        );
        bool holdingDraw = onFoot.BandDraw.IsPressed();
        if (aimPose != null)
        {
            aimPose.SetHeld(holdingDraw);
        }
        if (bandDraw != null)
        {
            bandDraw.SetHeld(holdingDraw);
        }
        if (look != null)
        {
            look.SetShootingView(holdingDraw);
        }
        if (slingshotFire != null)
        {
            slingshotFire.UpdateShotInput(holdingDraw, onFoot.Fire.WasPressedThisFrame());
        }
    }

    private void LateUpdate()
    {
        look.ProcessLook(
            onFoot.Look.ReadValue<Vector2>()
        );
    }

    private void OnEnable()
    {
        onFoot.Enable();
    }

    private void OnDisable()
    {
        onFoot.Disable();
        if (aimPose != null)
        {
            aimPose.SetHeld(false);
        }
        if (bandDraw != null)
        {
            bandDraw.SetHeld(false);
        }
        if (look != null)
        {
            look.SetShootingView(false);
        }
        if (slingshotFire != null)
        {
            slingshotFire.CancelShot();
        }
    }
}
