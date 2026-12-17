using UnityEngine;
using UnityEngine.UI;

public class SpeedometerAnimator : MonoBehaviour
{
    [SerializeField] private PlayerTankPhysics playerTankPhysics;
    [SerializeField] private Image speedImage;
    [SerializeField] private Image topSpeedImage;
    [SerializeField] private float meterTopSpeed = 200f;
    
    void Update()
    {
        float speed = playerTankPhysics.GetCurrentSpeed(false);
        float topSpeed = playerTankPhysics.GetTopSpeed(true);

        topSpeedImage.fillAmount = topSpeed/meterTopSpeed;
        speedImage.fillAmount = Mathf.Lerp(speedImage.fillAmount, speed/meterTopSpeed, Time.deltaTime * 5f);
    }
}
