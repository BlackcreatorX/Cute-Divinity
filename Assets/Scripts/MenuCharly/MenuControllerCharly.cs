using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Controls the main menu panels and their transitions.</summary>
public class MenuControllerCharly : MonoBehaviour
{
    [Header("Scene")]
    [SerializeField] private string gameSceneName = "Charly";

    [Header("Transition")]
    [SerializeField, Min(0.1f)] private float transitionDuration = 0.48f;
    [SerializeField, Min(0f)] private float slideDistance = 90f;
    [SerializeField] private AnimationCurve transitionEase = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 2.5f), new Keyframe(1f, 1f, 0f, 0f));

    private RectTransform mainPanel;
    private RectTransform settingsPanel;
    private CanvasGroup mainGroup;
    private CanvasGroup settingsGroup;
    private Coroutine transitionRoutine;
    private bool isTransitioning;

    private void Awake()
    {
        Transform canvasRoot = transform;
        mainPanel = canvasRoot.Find("MainMenuPanel") as RectTransform;
        settingsPanel = canvasRoot.Find("SettingsPanel") as RectTransform;

        if (mainPanel == null || settingsPanel == null)
        {
            Debug.LogError("MenuControllerCharly needs MainMenuPanel and SettingsPanel as direct children.", this);
            enabled = false;
            return;
        }

        mainGroup = GetOrAddCanvasGroup(mainPanel.gameObject);
        settingsGroup = GetOrAddCanvasGroup(settingsPanel.gameObject);

        FindButton(mainPanel, "PlayButton")?.onClick.AddListener(Play);
        FindButton(mainPanel, "SettingsButton")?.onClick.AddListener(OpenSettings);
        FindButton(mainPanel, "ExitButton")?.onClick.AddListener(Quit);
        FindButton(settingsPanel, "BackButton")?.onClick.AddListener(CloseSettings);

        Slider masterSlider = FindSlider(settingsPanel, "MasterSlider");
        if (masterSlider == null)
            masterSlider = FindSlider(settingsPanel, "MasterVolume");
        float savedVolume = PlayerPrefs.GetFloat("CuteDivinity.MasterVolume", AudioListener.volume);
        AudioListener.volume = savedVolume;
        if (masterSlider != null)
        {
            masterSlider.SetValueWithoutNotify(savedVolume);
            masterSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        mainPanel.gameObject.SetActive(true);
        settingsPanel.gameObject.SetActive(false);
        mainGroup.alpha = 1f;
        mainGroup.interactable = true;
        mainGroup.blocksRaycasts = true;
    }

    private static CanvasGroup GetOrAddCanvasGroup(GameObject target)
    {
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        return group != null ? group : target.AddComponent<CanvasGroup>();
    }

    private static Button FindButton(Transform parent, string objectName)
    {
        Transform target = parent.Find(objectName);
        return target != null ? target.GetComponent<Button>() : null;
    }

    private static Slider FindSlider(Transform parent, string objectName)
    {
        Transform target = parent.Find(objectName);
        return target != null ? target.GetComponent<Slider>() : null;
    }

    public void OpenSettings()
    {
        TransitionTo(settingsPanel, settingsGroup, mainPanel, mainGroup, 1f);
    }

    public void CloseSettings()
    {
        TransitionTo(mainPanel, mainGroup, settingsPanel, settingsGroup, -1f);
    }

    private void TransitionTo(RectTransform incoming, CanvasGroup incomingGroup,
        RectTransform outgoing, CanvasGroup outgoingGroup, float direction)
    {
        if (isTransitioning || incoming.gameObject.activeSelf)
            return;

        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(AnimatePanels(incoming, incomingGroup, outgoing, outgoingGroup, direction));
    }

    private IEnumerator AnimatePanels(RectTransform incoming, CanvasGroup incomingGroup,
        RectTransform outgoing, CanvasGroup outgoingGroup, float direction)
    {
        isTransitioning = true;
        incoming.gameObject.SetActive(true);
        incomingGroup.interactable = false;
        incomingGroup.blocksRaycasts = false;
        outgoingGroup.interactable = false;
        outgoingGroup.blocksRaycasts = false;

        Vector2 incomingHome = incoming.anchoredPosition;
        Vector2 outgoingHome = outgoing.anchoredPosition;
        Vector3 incomingScale = incoming.localScale;
        Vector3 outgoingScale = outgoing.localScale;
        incoming.anchoredPosition = incomingHome + Vector2.right * (slideDistance * direction);
        incoming.localScale = incomingScale * 0.94f;
        incomingGroup.alpha = 0f;

        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float eased = transitionEase != null ? transitionEase.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);

            incoming.anchoredPosition = Vector2.LerpUnclamped(incomingHome + Vector2.right * (slideDistance * direction), incomingHome, eased);
            outgoing.anchoredPosition = Vector2.LerpUnclamped(outgoingHome, outgoingHome - Vector2.right * (slideDistance * direction * 0.35f), eased);
            incoming.localScale = Vector3.LerpUnclamped(incomingScale * 0.94f, incomingScale, eased);
            outgoing.localScale = Vector3.LerpUnclamped(outgoingScale, outgoingScale * 0.97f, eased);
            incomingGroup.alpha = eased;
            outgoingGroup.alpha = 1f - eased;
            yield return null;
        }

        incoming.anchoredPosition = incomingHome;
        outgoing.anchoredPosition = outgoingHome;
        incoming.localScale = incomingScale;
        outgoing.localScale = outgoingScale;
        incomingGroup.alpha = 1f;
        outgoingGroup.alpha = 0f;
        incomingGroup.interactable = true;
        incomingGroup.blocksRaycasts = true;
        outgoing.gameObject.SetActive(false);
        outgoingGroup.alpha = 1f;
        isTransitioning = false;
        transitionRoutine = null;
    }

    public void Play()
    {
        if (!isTransitioning && !string.IsNullOrWhiteSpace(gameSceneName))
            StartCoroutine(LoadGame());
    }

    private IEnumerator LoadGame()
    {
        isTransitioning = true;
        mainGroup.interactable = false;
        mainGroup.blocksRaycasts = false;

        Vector2 home = mainPanel.anchoredPosition;
        Vector3 scale = mainPanel.localScale;
        float elapsed = 0f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float eased = transitionEase != null ? transitionEase.Evaluate(t) : Mathf.SmoothStep(0f, 1f, t);
            mainGroup.alpha = 1f - eased;
            mainPanel.anchoredPosition = home + Vector2.up * (slideDistance * eased * 0.35f);
            mainPanel.localScale = Vector3.LerpUnclamped(scale, scale * 1.04f, eased);
            yield return null;
        }

        SceneManager.LoadScene(gameSceneName);
    }

    public void Quit()
    {
        Application.Quit();
    }

    private static void SetMasterVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat("CuteDivinity.MasterVolume", value);
    }
}
