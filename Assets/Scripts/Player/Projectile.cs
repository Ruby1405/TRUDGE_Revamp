using UnityEngine;
using System.Collections;

public class Projectile : MonoBehaviour
{
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private GameObject explosionParticle;
    [SerializeField] private float projectileSpeed = 10f;
    [SerializeField] private Rigidbody rb;
    private float currentSpeed;
    private GameObject shooter;
    private bool isFalling = false;
    private bool isHit = false;
    private void Start()
    {
        isHit = false;
        Destroy(gameObject, 4f);
    }
    public void PrepareProjectile(GameObject shooter, Transform target, float speedMultiplier)
    {
        if (target == null)
        {
            if(speedMultiplier < 0.5f)
            {
                speedMultiplier = 0.5f;
            }
            currentSpeed = projectileSpeed * speedMultiplier;
            StartCoroutine(DeathTimer());
        }
        else
        {
            PlayerTankPhysics shooterMove = shooter.GetComponent<PlayerTankPhysics>();
            if (shooterMove != null) currentSpeed = shooterMove.GetCurrentSpeed() + 10;
        }
        
        this.shooter = shooter;
    }

    private void FixedUpdate()
    {
        if (isFalling) return;

        rb.linearVelocity = transform.forward * currentSpeed;
        
    }

    IEnumerator DeathTimer()
    {
        yield return new WaitForSeconds(0.5f);
        isFalling = true;
        rb.useGravity = true;
    }


    private void OnTriggerEnter(Collider col)
    {
        if (shooter == null) return;
        if (col.CompareTag("IceEntry")) return;
        if (col.CompareTag("LakeExit")) return;
        if (col.transform.IsChildOf(shooter.transform) || isHit)
        {
            return;
        }

        if(col.gameObject.layer == 6)
        {
            GameObject particle = Instantiate(explosionParticle, new Vector3(transform.position.x, transform.position.y + 10, transform.position.z), Quaternion.identity);
            Destroy(particle, 2f);
            Debug.Log("Hit ground");
        }
        else
        {
            GameObject particle = Instantiate(explosionParticle, transform.position, Quaternion.identity);
            Destroy(particle, 2f);
            Debug.Log("Hit " + col.gameObject.name);
        }

        if (col.CompareTag("Shield"))
        {
            isHit = true;
            PlayerHit hit = col.transform.root.GetComponentInChildren<PlayerHit>();
            hit.HitShield();
            Destroy(col.gameObject);
            Destroy(gameObject);
        }
        else if (col.CompareTag("Player"))
        {
            isHit = true;
            PlayerHit hit = col.transform.root.GetComponentInChildren<PlayerHit>();
            if (hit != null)
            {
                hit.Hit(false);
            }
            Destroy(gameObject);
        }
        
        Destroy(gameObject);
    }

    private void OnCollisionEnter(Collision col)
    {
        if (col.transform.IsChildOf(shooter.transform))
        {
            return;
        }
        Debug.Log("Hit solid collider");
        GameObject particle = Instantiate(explosionParticle, transform.position, Quaternion.identity);
        Destroy(particle, 2f);
        Destroy(gameObject);
    }
}
