using UnityEngine;
using System.IO;

public class IntersectionDebugger : MonoBehaviour
{
    private float timer = 0f;
    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= 1.0f)
        {
            timer = 0f;
            IntersectionManager manager = FindAnyObjectByType<IntersectionManager>();
            if (manager != null)
            {
                string log = $"[{Time.time}] CurrentCar: {(manager.currentCar != null ? manager.currentCar.name : "NULL")}\n";
                CarAI[] cars = FindObjectsByType<CarAI>(FindObjectsInactive.Exclude);
                log += $"Total Cars in Scene: {cars.Length}\n";
                foreach(var c in cars) {
                    log += $"- {c.name}: Wait={c.isWaitingAtIntersection}, Dist={Vector2.Distance(c.transform.position, new Vector2(0.5f, 0.5f))}, Speed={c.GetComponent<Rigidbody2D>().linearVelocity.magnitude}, Timer={c.waitTimer}\n";
                }
                File.WriteAllText("intersection_log.txt", log);
            }
        }
    }
}
