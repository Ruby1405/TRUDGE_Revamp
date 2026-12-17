using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerTankPhysics : Tankphysics
{
    #region Component refs
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Transform rotationRoot;
    [SerializeField] private GroundNormalSampling groundNormalSampling;
    #endregion

    #region Input vars
    private Vector2 moveInputVector;
    private bool accelerationInput;
    private bool reversingInput;
    #endregion
    
    #region Movement vars
    [Header("Movement")]
    [Tooltip("Clamp on absolute velocity magnitude. Set to 0 to disable.")]
    [SerializeField] private float topSpeed = 100f;
    [HideInInspector] public float externalTopSpeedModifier = 1f;
    [SerializeField] private float baseAcceleration = 50f;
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
    
    [Tooltip("Curve to modify tank roll based on sideways speed (x = speed/topSpeed, y = degrees)")]
    [SerializeField] private AnimationCurve rollOverSidewaysSpeed = AnimationCurve.Linear(0f, 0f, 1f, 10f);
    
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
    
    [Header("Uprighting")]
    
    [Tooltip("How fast the vehicle uprights itself when on the ground")]
    [SerializeField] private float onGroundUprightingSpeed = 5f;
    
    [Tooltip("How fast the vehicle uprights itself when in the air")]
    [SerializeField] private float inAirUprightingSpeed = 1f;
    
    [Tooltip("Bellow this y level tank will slip around :)")]
    [SerializeField] private float iceYLevel = -3f;
    #endregion
    
    [Header("Gizmo display settings")]
    [SerializeField] private ShowGizmoEnum showLocalAxes = ShowGizmoEnum.Never;
    [SerializeField] private ShowGizmoEnum showForces = ShowGizmoEnum.Always;

    private GroundNormalSampling.GroundSample groundSample;

    #region Public methods
    [HideInInspector]public bool canTurn = true;
    public float GetTopSpeed(bool netTopSpeed) => netTopSpeed? topSpeed * externalTopSpeedModifier : topSpeed;
    public float GetCurrentSpeed(bool absolute = false) =>
        absolute ?
            rb.linearVelocity.magnitude :
            Vector3.Dot(rb.linearVelocity, rotationRoot.forward);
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
        groundSample = groundNormalSampling.Sample();
        ProcessAnimation();
        ProcessMovement();
        ProcessFriction();
    }
    #endregion

    #region Movement
    private void ProcessAnimation()
    {
        // Add roll when drifting
        float sidewaysSpeed = Vector3.Dot( rb.linearVelocity, rotationRoot.right);
        float sign = Mathf.Sign(sidewaysSpeed);
        float t = Mathf.Abs(sidewaysSpeed) / topSpeed;
        float roll = rollOverSidewaysSpeed.Evaluate(t) * -sign;
        Vector3 localUp = Quaternion.AngleAxis(roll, Vector3.Cross(transform.right, groundSample.Normal)) * groundSample.Normal;

        // Align vehicle to ground normal
        rotationRoot.rotation = Quaternion.Slerp(
            rotationRoot.rotation,
            Quaternion.FromToRotation(Vector3.up, localUp) * Quaternion.LookRotation(transform.forward),
            Time.fixedDeltaTime * (groundSample.IsGrounded ? onGroundUprightingSpeed : inAirUprightingSpeed)
        );

        // Move vehicle up if too low (avoid clipping)
        int groPoiCount = 0;
        float groundHeight = 0;
        for (int i = 0; i < GroundNormalSampling.VERTICES_COUNT; i++)
        {
            if (!groundSample.DidHits[i]) continue;

            groPoiCount++;
            groundHeight += groundSample.SampleVertices[i].y;
        }
        groundHeight = groundHeight/groPoiCount - transform.position.y;
        if (groundHeight >= 0)
            rotationRoot.localPosition = new Vector3(0,Mathf.Lerp(rotationRoot.localPosition.y,groundHeight,Time.deltaTime*5),0);
    }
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
    public void OnDrawGizmos()
    {
        if (showLocalAxes == ShowGizmoEnum.Always) DrawLocalAxesGizmos();
        if (showForces == ShowGizmoEnum.Always) DrawForces();
    }
    public void OnDrawGizmosSelected()
    {
        if (showLocalAxes == ShowGizmoEnum.Selected) DrawLocalAxesGizmos();
        if (showForces == ShowGizmoEnum.Selected) DrawForces();
    }
    private void DrawLocalAxesGizmos()
    {
        // Draw rotated up
        Gizmos.color = Color.green;
        Gizmos.DrawLine(
            transform.position,
            transform.position + rotationRoot.up * 5f
        );

        // Draw rotated forward
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(
            transform.position,
            transform.position + rotationRoot.forward * 5f
        );

        // Draw rotated right
        Gizmos.color = Color.red;
        Gizmos.DrawLine(
            transform.position,
            transform.position + rotationRoot.right * 5f
        );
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
