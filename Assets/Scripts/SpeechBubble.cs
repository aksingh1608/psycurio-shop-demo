using System.Collections;
using TMPro;
using UnityEngine;

public class SpeechBubble : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI label;
    private Coroutine hideRoutine;
    private Camera cam;

    private void Awake() => cam = Camera.main;

    // Parallel to the camera's image plane, so the bubble reads square instead of skewed
    // in perspective (looking at the camera position tilts it when it is off-centre).
    private void LateUpdate()
    {
        if (cam != null) transform.rotation = cam.transform.rotation;
    }

    public void Show(string text, float duration)
    {
        SetText(text);
        if (hideRoutine != null) StopCoroutine(hideRoutine);
        hideRoutine = StartCoroutine(HideAfter(duration));
    }

    /// <summary>Shows text that stays until Hide() or another Show replaces it.</summary>
    public void ShowPersistent(string text)
    {
        SetText(text);
        if (hideRoutine != null) StopCoroutine(hideRoutine);
        hideRoutine = null;
    }

    public void Hide() => gameObject.SetActive(false);

    private void SetText(string text)
    {
        gameObject.SetActive(true);
        label.text = text;
    }

    private IEnumerator HideAfter(float t)
    {
        yield return new WaitForSeconds(t);
        gameObject.SetActive(false);
    }
}