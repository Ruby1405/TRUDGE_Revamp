using UnityEngine;

public class Tankphysics : MonoBehaviour
{
    #region Component refs
    [SerializeField] protected Rigidbody rb;
    [SerializeField] protected Transform rotationRoot;
    [SerializeField] protected GroundNormalSampling groundNormalSampling;
    #endregion
    
    [Tooltip("Will be used to clamp absolute velocity magnitude in PlayerTankPhysics. Set to 0 to disable.")]
    [SerializeField] protected float topSpeed = 100f;
    
    [Tooltip("Curve to modify tank roll based on sideways speed (x = speed/topSpeed, y = degrees)")]
    [SerializeField] private AnimationCurve rollOverSidewaysSpeed = AnimationCurve.Linear(0f, 0f, 1f, 10f);
    
    [Header("Uprighting")]
    
    [Tooltip("How fast the vehicle uprights itself when on the ground")]
    [SerializeField] private float onGroundUprightingSpeed = 5f;
    
    [Tooltip("How fast the vehicle uprights itself when in the air")]
    [SerializeField] private float inAirUprightingSpeed = 1f;
    
    [Header("Gizmo display settings")]
    [SerializeField] private ShowGizmoEnum showLocalAxes = ShowGizmoEnum.Never;
    
    protected GroundNormalSampling.GroundSample groundSample;
    
    public float GetCurrentSpeed(bool absolute = false) =>
        absolute ?
            rb.linearVelocity.magnitude :
            Vector3.Dot(rb.linearVelocity, rotationRoot.forward);
    
    // Update is called once per frame
    public virtual void FixedUpdate()
    {
        groundSample = groundNormalSampling.Sample();
        ProcessAnimation();
    }
    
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
    
    #region Debug
    public virtual void OnDrawGizmos()
    {
        if (showLocalAxes == ShowGizmoEnum.Always) DrawLocalAxesGizmos();
    }
    public virtual void OnDrawGizmosSelected()
    {
        if (showLocalAxes == ShowGizmoEnum.Selected) DrawLocalAxesGizmos();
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
    #endregion
    
}
