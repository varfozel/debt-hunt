using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DebtOutcomeUI : MonoBehaviour
{
    public static DebtOutcomeUI Instance { get; private set; }

    [Header("References (Optional — auto-resolved if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerController playerController;

    [Header("Panel Elements")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private Button evacuateButton;
    [SerializeField] private Button stayButton;

    private bool isShowingChoice;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    private void Start()
    {
        ResolveReferences();

        if (evacuateButton != null)
            evacuateButton.onClick.AddListener(OnEvacuateClicked);

        if (stayButton != null)
            stayButton.onClick.AddListener(OnStayClicked);

        if (gameManager != null)
            gameManager.OnRunStateChanged += HandleRunStateChanged;

        if (panelRoot != null)
            panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (gameManager != null)
            gameManager.OnRunStateChanged -= HandleRunStateChanged;
    }

    private void Update()
    {
        if (!isShowingChoice)
            return;

        // Keyboard shortcuts in addition to clicking UI buttons
        if (Input.GetKeyDown(KeyCode.F1))
            OnEvacuateClicked();
        else if (Input.GetKeyDown(KeyCode.F2))
            OnStayClicked();
    }

    public void ShowDebtPaidChoice()
    {
        ResolveReferences();
        isShowingChoice = true;

        if (panelRoot != null)
            panelRoot.SetActive(true);

        if (titleText != null)
        {
            titleText.text = "БОРГ СПЛАЧЕНО!";
            titleText.color = new Color(0.35f, 0.95f, 0.45f);
        }

        if (descriptionText != null)
        {
            int money = gameManager != null ? gameManager.CurrentMoney : 0;
            descriptionText.text =
                $"Ви виплатили всю суму боргу!\nЗалишок на рахунку: ${money}\n\n" +
                "Оберіть подальшу дію (кнопкою або F1 / F2):";
        }

        if (evacuateButton != null)
            evacuateButton.gameObject.SetActive(true);

        if (stayButton != null)
            stayButton.gameObject.SetActive(true);

        SetCursorUnlocked(true);
    }

    public void ShowExtractedBanner()
    {
        isShowingChoice = false;

        if (panelRoot != null)
            panelRoot.SetActive(true);

        if (titleText != null)
        {
            titleText.text = "ЕВАКУАЦІЯ УСПІШНА!";
            titleText.color = new Color(0.35f, 0.95f, 0.45f);
        }

        if (descriptionText != null)
        {
            int money = gameManager != null ? gameManager.CurrentMoney : 0;
            descriptionText.text = $"Забіг завершено перемогою.\nЗалишок команди: ${money}";
        }

        if (evacuateButton != null)
            evacuateButton.gameObject.SetActive(false);

        if (stayButton != null)
            stayButton.gameObject.SetActive(false);

        SetCursorUnlocked(true);
    }

    public void ShowCompleteVictoryBanner()
    {
        isShowingChoice = false;

        if (panelRoot != null)
            panelRoot.SetActive(true);

        if (titleText != null)
        {
            titleText.text = "ПОВНА ПЕРЕМОГА!";
            titleText.color = new Color(1.0f, 0.86f, 0.25f);
        }

        if (descriptionText != null)
        {
            int money = gameManager != null ? gameManager.CurrentMoney : 0;
            descriptionText.text =
                "Борг сплачено, монстра знищено!\n" +
                $"Ліс очищено від Вовкулаки. Залишок команди: ${money}";
        }

        if (evacuateButton != null)
            evacuateButton.gameObject.SetActive(false);

        if (stayButton != null)
            stayButton.gameObject.SetActive(false);

        SetCursorUnlocked(true);
    }

    public void ShowDefeatBanner()
    {
        isShowingChoice = false;

        if (panelRoot != null)
            panelRoot.SetActive(true);

        if (titleText != null)
        {
            titleText.text = "ПОРАЗКА";
            titleText.color = new Color(1.0f, 0.30f, 0.25f);
        }

        if (descriptionText != null)
        {
            int money = gameManager != null ? gameManager.CurrentMoney : 0;
            int debt = gameManager != null ? gameManager.TargetDebt : 1000;
            descriptionText.text = $"6-та ніч закінчилася, а борг не сплачено.\nЗібрано: ${money} / ${debt}";
        }

        if (evacuateButton != null)
            evacuateButton.gameObject.SetActive(false);

        if (stayButton != null)
            stayButton.gameObject.SetActive(false);

        SetCursorUnlocked(true);
    }

    public void HidePanel()
    {
        isShowingChoice = false;

        if (panelRoot != null)
            panelRoot.SetActive(false);

        SetCursorUnlocked(false);
    }

    private void OnEvacuateClicked()
    {
        ResolveReferences();
        if (gameManager != null)
            gameManager.ChooseEvacuate();

        ShowExtractedBanner();
    }

    private void OnStayClicked()
    {
        ResolveReferences();
        if (gameManager != null)
            gameManager.ChooseStayForHunt();

        HidePanel();
    }

    private void HandleRunStateChanged(GameManager.RunState state)
    {
        if (state == GameManager.RunState.Defeated)
            ShowDefeatBanner();
        else if (state == GameManager.RunState.Extracted)
            ShowExtractedBanner();
        else if (state == GameManager.RunState.CompleteVictory)
            ShowCompleteVictoryBanner();
    }

    private void SetCursorUnlocked(bool unlocked)
    {
        ResolveReferences();
        if (playerController != null)
        {
            playerController.SetCursorLocked(!unlocked);
        }
        else
        {
            Cursor.lockState = unlocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlocked;
        }
    }

    private void ResolveReferences()
    {
        if (gameManager == null)
            gameManager = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>();

        if (playerController == null)
            playerController = FindFirstObjectByType<PlayerController>();
    }
}
