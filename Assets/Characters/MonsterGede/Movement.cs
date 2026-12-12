using UnityEngine;

public class Movement : MonoBehaviour
{
    public float movespeed = 5f;

    void Update()
    {
        
        if (Input.GetKey(KeyCode.A))
        {
            transform.position += Vector3.left * movespeed * Time.deltaTime;

          
            transform.rotation = Quaternion.Euler(0f, 0f, 0f);
        }

       
        if (Input.GetKey(KeyCode.D))
        {
            transform.position += Vector3.right * movespeed * Time.deltaTime;

         
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }
}