using UnityEngine;

public class GameTaskReporter : MonoBehaviour
{
    [SerializeField] private string taskId = "OfficeManifest";

    public void Complete()
    {
        if (GameProgressManager.Instance != null)
            GameProgressManager.Instance.CompleteTaskOnce(taskId);
    }
}