using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 태블릿 홈 화면의 앱 아이콘. 누르면 연결된 앱 화면을 연다.
/// </summary>
[RequireComponent(typeof(Button))]
public class TabletAppIcon : MonoBehaviour
{
    [Tooltip("이 아이콘을 누르면 열리는 앱 화면")]
    [SerializeField] private GameObject app;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OpenApp);
    }

    private void OpenApp()
    {
        if (TabletUI.Instance != null) TabletUI.Instance.OpenApp(app);
    }
}
