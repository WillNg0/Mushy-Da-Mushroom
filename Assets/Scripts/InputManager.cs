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
    private bool blockAimUntilRelease = false;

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

        // Crouch while Left Ctrl is held
        onFoot.Crouch.performed += ctx =>
            move.SetCrouching(true);

        // Stand up when Left Ctrl is released
        onFoot.Crouch.canceled += ctx =>
            move.SetCrouching(false);
    }

    private void Update()
    {
        Vector2 movementInput = onFoot.Movement.ReadValue<Vector2>();

        // Check whether the player is holding ADS.
        bool aimButtonHeld = onFoot.BandDraw.IsPressed();

        // Allow aiming again once RMB is released.
        if (!aimButtonHeld)
        {
            blockAimUntilRelease = false;
        }

        // Roll takes priority over ADS.
        if (onFoot.Roll.WasPressedThisFrame())
        {
            bool wasRolling = move.IsRolling;

            move.TryRoll(movementInput);

            // Only cancel ADS if the roll successfully started.
            if (!wasRolling && move.IsRolling)
            {
                blockAimUntilRelease = true;

                // Cancel any slingshot shot being prepared.
                if (slingshotFire != null)
                {
                    slingshotFire.CancelShot();
                }
            }
        }

        move.ProcessMove(movementInput);

        // ADS is disabled during rolling and until RMB is released.
        bool holdingDraw =
            aimButtonHeld &&
            !move.IsRolling &&
            !blockAimUntilRelease;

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
            bool canFire =
                !move.IsRolling &&
                !blockAimUntilRelease;

            slingshotFire.UpdateShotInput(
                holdingDraw,
                canFire && onFoot.Fire.WasPressedThisFrame()
            );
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
        if (move != null)
        {
            move.SetCrouching(false);
        }
    }
}
