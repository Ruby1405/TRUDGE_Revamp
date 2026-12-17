using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerTankPhysics : Tankphysics
{
    #region Input vars
    private Vector2 moveInputVector;
    private bool accelerationInput;
    private bool reversingInput;
    #endregion
    
    #region Movement vars
    [Header("Movement")]
    
    [SerializeField] private float baseAcceleration = 50f;
    [HideInInspector] public float externalTopSpeedModifier = 1f;
    [HideInInspector] public float AccelerationGasModifier = 1f;
    
    [Tooltip("Curve to modify acceleration based on current speed")]
    [SerializeField] private AnimationCurve accelerationOverSpeedModifier = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField][Range(0f, 1f)] private float inAirAccelerationModifier = 0.1f;
    [HideInInspector] public bool externalIgnoreInAirAccelerationModifier = false;
    [HideInInspector] public float externalAccelerationModifier = 1f;
    [SerializeField] private float baseTurningSpeed = 3f;
    
    [Tooltip("Curve to modify turning speed based on current speed")]
    [SerializeField] private AnimationCurve turningSpeedOverSpeedModifier = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [SerializeField][Range(0f, 1f)] private float inAirTurningModifier = 0.1f;
    
    [Tooltip("If true, current speed will be calculated from absolute velocity rather than forward velocity. (Does not affect top speed clamping)")]
    [SerializeField] private bool baseSpeedOnAbsoluteVelocity = false;
    
    [Header("Friction")]
    
    [Tooltip("The maximum friction acting sideways on the vehicle")]
    [SerializeField] private float maxSidewaysFriction = 10f;
    
    // [Tooltip("Curve to modify sideways friction based on sideways velocity")]
    // [SerializeField] private AnimationCurve sidewaysFrictionOverSpeedModifier = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [Tooltip("The required directional velocity required to reach max friction")]
    [SerializeField] private float velocityForMaxSidewaysFriction = 30f;
    
    [Tooltip("The maximum friction acting forward or backwards on the vehicle when the vehicle is not accelerating against the friction direction")]
    [SerializeField] private float maxForwardFriction = 10f;
    // [Tooltip("Curve to modify forward friction based on forward velocity")]
    // [SerializeField] private AnimationCurve forwardFrictionOverSpeedModifier = AnimationCurve.Linear(0f, 1f, 1f, 1f);
    [Tooltip("The required directional velocity required to reach max friction")]
    [SerializeField] private float velocityForMaxForwardFriction = 30f;
    
    [Header("Ice")]
    
    [Tooltip("Bellow this y level tank will slip around :)")]
    [SerializeField] private float iceYLevel = -3f;
    #endregion
    
    [Header("Gizmo display settings")]
    [SerializeField] private ShowGizmoEnum showForces = ShowGizmoEnum.Always;
    
    #region Public methods
    [HideInInspector]public bool canTurn = true;
    public float GetTopSpeed(bool netTopSpeed) => netTopSpeed? topSpeed * externalTopSpeedModifier : topSpeed;
    #endregion

    #region Input
    public void TurnInput(InputAction.CallbackContext context)
    {
        moveInputVector.x = context.ReadValue<float>();
    }

    public void GasInput(InputAction.CallbackContext context)
    {
        accelerationInput = context.performed;
    }

    public void ReverseInput(InputAction.CallbackContext context)
    {
        reversingInput = context.performed;
    }
    #endregion

    #region Unity methods
    public void Update()
    {
        moveInputVector.y = Mathf.Clamp((accelerationInput ? 1 : 0) - (reversingInput ? 1 : 0), -1f, 1f);
    }
    
    public override void FixedUpdate()
    {
        base.FixedUpdate();
        ProcessMovement();
        ProcessFriction();
    }
    #endregion

    #region Movement
    private void ProcessMovement()
    {
        // Turning
        if (canTurn){
        transform.Rotate(new Vector3( 0f,
            moveInputVector.x *
            // Base turning speed
            baseTurningSpeed *
            // Speed modifier
            turningSpeedOverSpeedModifier.Evaluate(
                baseSpeedOnAbsoluteVelocity ?
                    rb.linearVelocity.magnitude / topSpeed :
                    Vector3.Dot(rb.linearVelocity, rotationRoot.forward) / topSpeed
            ) *
            // Air modifier
            (groundSample.IsGrounded ? 1f : inAirTurningModifier) * 
            Mathf.Rad2Deg * Time.fixedDeltaTime,
        0f ));
        }

        // Acceleration
        rb.AddForce(
            // Direction
            rotationRoot.forward *
            // Input
            (moveInputVector.y *
            // Base acceleration
            baseAcceleration * 
            //Gas tanks
            AccelerationGasModifier *
            // Speed modifier
            accelerationOverSpeedModifier.Evaluate(
                baseSpeedOnAbsoluteVelocity ?
                    rb.linearVelocity.magnitude / topSpeed :
                    Vector3.Dot(rb.linearVelocity, rotationRoot.forward) / topSpeed
            ) *
            // Air modifier
            (groundSample.IsGrounded || externalIgnoreInAirAccelerationModifier ? 1f : inAirAccelerationModifier) *
            // External modifier
            externalAccelerationModifier),
            ForceMode.Acceleration
        );

        // Max speed clamp
        if (rb.linearVelocity.magnitude != 0 && rb.linearVelocity.magnitude > topSpeed * externalTopSpeedModifier)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * (topSpeed * externalTopSpeedModifier);
        }
    }
    private void ProcessFriction()
    {
        if (!groundSample.IsGrounded ) return;
        if (rb.transform.position.y < iceYLevel) return;
        // Sideways friction
        float rightVel = Vector3.Dot(rotationRoot.right, rb.linearVelocity);
        rb.AddForce(
            rotationRoot.right * (-1 * maxSidewaysFriction * Mathf.Clamp(rightVel / velocityForMaxSidewaysFriction, -1, 1)),
            ForceMode.Acceleration
        );

        // Forward friction
        float forwardVel = Vector3.Dot(rotationRoot.forward, rb.linearVelocity);
        // Don't apply if tank is accelerating
        if (Mathf.Sign(forwardVel) != Mathf.Sign(moveInputVector.y))
        {
            rb.AddForce(
                rotationRoot.forward * (-1 * maxForwardFriction * Mathf.Clamp(forwardVel / velocityForMaxForwardFriction, -1, 1)),
                ForceMode.Acceleration
            );
        }
    }
    #endregion

    #region Audio
    public float GetNormalizedSpeed()
    {
        float forwardSpeed = Mathf.Abs(Vector3.Dot(rb.linearVelocity, rotationRoot.forward));
        return Mathf.Clamp01(forwardSpeed / topSpeed);
    }
    #endregion

    #region Debug
    public override void OnDrawGizmos()
    {
        base.OnDrawGizmos();
        if (showForces == ShowGizmoEnum.Always) DrawForces();
    }
    public override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        if (showForces == ShowGizmoEnum.Selected) DrawForces();
    }
    private void DrawForces()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(
            transform.position,
            transform.position +
            transform.up * Vector3.Dot(rb.linearVelocity, rotationRoot.forward) * 0.1f
        );
        Gizmos.color = Color.red;
        Gizmos.DrawLine(
            transform.position,
            transform.position + 
            transform.right * Vector3.Dot(rb.linearVelocity, rotationRoot.right) * 0.1f
        );
        
        if (groundSample.IsGrounded)
        {
            Gizmos.color = Color.cyan;
            float rightVel = Vector3.Dot(rotationRoot.right, rb.linearVelocity);
            Gizmos.DrawLine(
                transform.position,
                transform.position +
                rotationRoot.right * (-0.1f * maxSidewaysFriction * Mathf.Clamp(rightVel / velocityForMaxForwardFriction, -1, 1))
            );

            Gizmos.color = Color.yellow;
            float forwardVel = Vector3.Dot(rotationRoot.forward, rb.linearVelocity);
            // Don't apply if tank is accelerating
            if (Mathf.Sign(forwardVel) != Mathf.Sign(moveInputVector.y))
            {
                Gizmos.DrawLine(
                    transform.position,
                    transform.position +
                    rotationRoot.up * (-0.1f * maxForwardFriction * Mathf.Clamp(forwardVel / velocityForMaxSidewaysFriction, -1, 1))
                );
            }
        }
    }
    #endregion
}
