using UnityEngine;

public class CameraIndicatorFollow : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Vector2 offset;
    [SerializeField] private bool lockRotation = true;

    private void Awake()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                player = playerObj.transform;
            }
        }
    }

    private void LateUpdate()
    {
        if (player == null)
        {
            return;
        }

        Vector3 currentPos = transform.position;
        transform.position = new Vector3(
            player.position.x + offset.x,
            player.position.y + offset.y,
            currentPos.z
        );

        if (lockRotation)
        {
            transform.rotation = Quaternion.identity;
        }
    }
}