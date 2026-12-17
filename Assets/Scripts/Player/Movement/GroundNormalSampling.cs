using System;
using System.Collections.Generic;
using UnityEngine;

public class GroundNormalSampling : MonoBehaviour
{
    [Header("Gizmo display settings")]
    [SerializeField] private ShowGizmoEnum showRig = ShowGizmoEnum.Selected;
    [SerializeField] private ShowGizmoEnum showGroundSample = ShowGizmoEnum.Always;


    [Header("Ground normal sampling")]
    [SerializeField] private LayerMask groundLayer;
    // [SerializeField] private float rayCastRigHeight = 3f;
    [Tooltip("Position of the raycast rig relative to the vehicle's origin (x: forward/back, y: up/down)")]
    [SerializeField] private Vector2 rayCastRigPosition = new Vector2(0f, 3f);
    [Tooltip("Size of the raycast rig (x: width, y: depth)")]
    [SerializeField] private Vector2 rayCastSamplePolygonSize = new Vector2(3f, 4f);
    [Tooltip("How long the raycasts are")]
    [SerializeField] private float rayCastLength = 6f;

    public const int VERTICES_COUNT = 4;

    private GroundSample lastResult = new GroundSample()
    {
        DidHits = new bool[VERTICES_COUNT],
        SampleVertices = new Vector3[VERTICES_COUNT],
        Normal = Vector3.up,
        IsGrounded = false
    };
    
    private Vector3[] rigPoints => new Vector3[]
    {
        // P0
        transform.position +
        // y
        transform.up * rayCastRigPosition.y +
        // z
        transform.forward * (rayCastRigPosition.x + rayCastSamplePolygonSize.y * .5f) +
        // x
        transform.right * (rayCastSamplePolygonSize.x * .5f),
        
        // P1
        transform.position +
        // y
        transform.up * rayCastRigPosition.y +
        // z
        transform.forward * (rayCastRigPosition.x - rayCastSamplePolygonSize.y * .5f) +
        // x
        transform.right * (rayCastSamplePolygonSize.x * .5f),

        // P2
        transform.position +
        // y
        transform.up * rayCastRigPosition.y +
        // z
        transform.forward * (rayCastRigPosition.x - rayCastSamplePolygonSize.y * .5f) +
        // x
        transform.right * (-rayCastSamplePolygonSize.x * .5f),

        // P3
        transform.position +
        // y
        transform.up * rayCastRigPosition.y +
        // z
        transform.forward * (rayCastRigPosition.x + rayCastSamplePolygonSize.y * .5f) +
        // x
        transform.right * (-rayCastSamplePolygonSize.x * .5f)
    };

    public struct GroundSample
    {
        public bool[] DidHits;
        public Vector3[] SampleVertices;
        public Vector3 Normal;
        public bool IsGrounded;
    }
    public GroundSample Sample()
    {
        Vector3 groundNormal;
        bool isGrounded;
        RaycastHit[] hitInfos = new RaycastHit[VERTICES_COUNT];
        Vector3[] sampleVertices = new Vector3[VERTICES_COUNT];
        bool[] didHits = new bool[VERTICES_COUNT];

        for (int i = 0; i < VERTICES_COUNT; i++)
        {
            didHits[i] = Physics.Raycast(
                rigPoints[i],
                Vector3.down,
                out hitInfos[i],
                rayCastLength,
                groundLayer);
        }

        int hitCount = 0;
        for (int i = 0; i < VERTICES_COUNT; i++)
        {
            if (!didHits[i]) continue;

            hitCount++;
            sampleVertices[i] = hitInfos[i].point;
        }

        isGrounded = hitCount >= 2;

        switch (hitCount)
        {
            case 4:
            {
                Vector3 normalCandidate0 = Vector3.Cross(
                sampleVertices[0] - sampleVertices[1],
                sampleVertices[0] - sampleVertices[3]
                ).normalized;

                Vector3 normalCandidate1 = Vector3.Cross(
                sampleVertices[3] - sampleVertices[0],
                sampleVertices[3] - sampleVertices[2]
                ).normalized;

                if (Vector3.Dot(sampleVertices[0] - sampleVertices[2], normalCandidate0) >= 0)
                {
                    Vector3 mirrorNormal = Vector3.Cross(
                        sampleVertices[2] - sampleVertices[3],
                        sampleVertices[2] - sampleVertices[1]
                    ).normalized;
                    groundNormal = (normalCandidate0 + mirrorNormal).normalized;
                }
                else
                {
                    Vector3 mirrorNormal = Vector3.Cross(
                        sampleVertices[1] - sampleVertices[2],
                        sampleVertices[1] - sampleVertices[0]
                    ).normalized;
                    groundNormal = (normalCandidate1 + mirrorNormal).normalized;
                }
            } break;
            case 3:
            {
                Vector3[] points = new Vector3[3];
                int pointI = 0;

                for (int i = 0; i < VERTICES_COUNT; i++)
                {
                    if(!didHits[i]) continue;

                    points[pointI++] = sampleVertices[i];
                }

                groundNormal = Vector3.Cross(
                    points[0] - points[1],
                    points[0] - points[2]
                ).normalized;
            } break;
            default:
            {
                groundNormal = Vector3.up;
            } break;
        }

        GroundSample result = new GroundSample
        {
            DidHits = didHits,
            SampleVertices = sampleVertices,
            Normal = groundNormal,
            IsGrounded = isGrounded
        };

        lastResult = result;
        return result;
    }

    #region Debug
    public void OnDrawGizmos()
    {
        if (showRig == ShowGizmoEnum.Always) DrawRigGizmos();
        if (showGroundSample == ShowGizmoEnum.Always) DrawGroundSampleGizmos();
    }
    public void OnDrawGizmosSelected()
    {
        if (showRig == ShowGizmoEnum.Selected) DrawRigGizmos();
        if (showGroundSample == ShowGizmoEnum.Selected) DrawGroundSampleGizmos();
    }

    private void DrawRigGizmos()
    {
        // Draw ground sample rig
        Gizmos.color = Color.cyan;
        Gizmos.DrawLineStrip(rigPoints, true);

        // Draw raycasts
        Gizmos.color = Color.yellow;
        Gizmos.DrawLineList(
            new Vector3[]
            {
                rigPoints[0],
                rigPoints[0] + Vector3.down * rayCastLength,

                rigPoints[1],
                rigPoints[1] + Vector3.down * rayCastLength,

                rigPoints[2],
                rigPoints[2] + Vector3.down * rayCastLength,

                rigPoints[3],
                rigPoints[3] + Vector3.down * rayCastLength
            }
        );
    }
    private void DrawGroundSampleGizmos()
    {
        
        // Draw ground normal
        Gizmos.color = Color.magenta;

        List<Vector3> points = new List<Vector3>();
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < lastResult.DidHits.Length; i++)
        {
            if (!lastResult.DidHits[i]) continue;
            points.Add(lastResult.SampleVertices[i]);
            sum += lastResult.SampleVertices[i];
        }

        Gizmos.DrawLineStrip(points.ToArray(), true);
        // Gizmos.DrawLine(
        //     (points[0] + points[1] + points[2]) / 3f,
        //     (points[0] + points[1] + points[2]) / 3f + groundNormal * 2f
        // );
        Gizmos.DrawLine(
            sum / points.Count,
            sum / points.Count + lastResult.Normal * 2f
        );
    }
    #endregion
}
