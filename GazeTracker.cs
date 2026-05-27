using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace GazeTracking
{
    [RequireComponent(typeof(Camera))]
    public class GazeTracker : MonoBehaviour
    {
        [Header("Google Sheets Integration")]
        [Tooltip("Paste your Google Apps Script Web App URL here.")]
        public string googleAppsScriptUrl = "";

        [Header("Custom UI Integration")]
        [Tooltip("Drag your scene's custom 'send' Button here. The script will automatically link its click event!")]
        public Button customSyncButton;

        [Header("Gaze Settings")]
        [Tooltip("How far the user can look to detect a machine.")]
        public float maxRaycastDistance = 30.0f;

        [Tooltip("How many seconds the user must continuously look at a machine to log a count.")]
        public float requiredDwellTime = 1.5f;

        [Tooltip("Cooldown in seconds before the same machine can be triggered again.")]
        public float triggerCooldown = 2.0f;

        [Header("Aesthetics & Colors")]
        [Tooltip("Color of the HUD accent when inspecting an object.")]
        public Color accentColor = new Color(0.0f, 0.8f, 1.0f, 1.0f); // Sleek AR Cyan
        public Color successColor = new Color(0.2f, 0.85f, 0.4f, 1.0f); // Soft Emerald Green

        // Local Session Counts
        [Header("Live Session Data (Read Only)")]
        public int cncCount = 0;
        public int robotArmCount = 0;
        public int wattEngineCount = 0;

        // Gaze State
        private Camera mainCamera;
        private GazeTarget currentTarget;
        private float dwellTimer = 0.0f;
        private bool isLogged = false;
        private float cooldownTimer = 0.0f;
        private string lastTriggeredMachine = "";

        // UI Panel References
        private GameObject hudCanvasInstance;
        private RectTransform reticleContainer;
        private Image reticleProgressRing;
        
        // Gaze Bottom Card
        private CanvasGroup bottomCardCG;
        private Text bottomCardTitleText;
        private Text bottomCardNameText;
        private Image bottomCardProgressBar;
        
        // Session Stats HUD (Top-Left)
        private Text sessionStatsText;
        
        // Dynamic Sync Button Reference (if spawned dynamically)
        private Button dynamicSyncButton;
        private Text syncButtonText;
        private bool isSyncing = false;

        // Toast Notification
        private CanvasGroup toastCG;
        private Text toastText;
        private Coroutine toastCoroutine;

        private void Start()
        {
            mainCamera = GetComponent<Camera>();

            // Setup the premium AR HUD (reticle, bottom card, top-left stats list) automatically!
            CreateDynamicARHUD();

            // Setup the sync button (either bind your custom button or spawn a fallback)
            SetupSyncButton();
            
            UpdateSessionHUD();
        }

        private void Update()
        {
            if (mainCamera == null) return;

            // Handle look cooldown timer
            if (cooldownTimer > 0)
            {
                cooldownTimer -= Time.deltaTime;
            }

            // Raycast from the center of the camera viewport
            Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            RaycastHit hit;

            if (Physics.Raycast(ray, out hit, maxRaycastDistance))
            {
                GazeTarget target = hit.collider.GetComponentInParent<GazeTarget>();
                if (target == null)
                {
                    target = hit.collider.GetComponent<GazeTarget>();
                }

                if (target != null)
                {
                    HandleTargetGaze(target);
                }
                else
                {
                    HandleNoGaze();
                }
            }
            else
            {
                HandleNoGaze();
            }

            // Animate UI elements smoothly
            UpdateHUDAnimations();
        }

        private void HandleTargetGaze(GazeTarget target)
        {
            if (currentTarget != target)
            {
                currentTarget = target;
                dwellTimer = 0.0f;
                isLogged = false;
            }

            if (isLogged || (lastTriggeredMachine == target.machineName && cooldownTimer > 0))
            {
                return;
            }

            dwellTimer += Time.deltaTime;

            if (dwellTimer >= requiredDwellTime)
            {
                IncrementLocalCount(target.machineName);
            }
        }

        private void HandleNoGaze()
        {
            currentTarget = null;
            dwellTimer = Mathf.MoveTowards(dwellTimer, 0.0f, Time.deltaTime * 2.0f);
            isLogged = false;
        }

        private void IncrementLocalCount(string machineName)
        {
            isLogged = true;
            cooldownTimer = triggerCooldown;
            lastTriggeredMachine = machineName;

            // Match and increment local counts (case-insensitive)
            string trimmedName = machineName.Trim().ToLower();
            if (trimmedName == "cnc" || trimmedName.Contains("cnc"))
            {
                cncCount++;
            }
            else if (trimmedName == "robot arm" || trimmedName.Contains("robot"))
            {
                robotArmCount++;
            }
            else if (trimmedName == "watt engine" || trimmedName.Contains("watt") || trimmedName.Contains("steam") || trimmedName.Contains("maszyna"))
            {
                wattEngineCount++;
            }
            else
            {
                Debug.LogWarning($"[GazeTracker] Machine name '{machineName}' didn't match column mappings. Logged locally under matching category.");
            }

            UpdateSessionHUD();
            Debug.Log($"[GazeTracker] Registered gaze on '{machineName}'! Current counts: CNC={cncCount}, Robot Arm={robotArmCount}, Watt Engine={wattEngineCount}");

            // Play clean synthesized chime sound
            AudioSource audio = GetComponent<AudioSource>();
            if (audio == null)
            {
                audio = gameObject.AddComponent<AudioSource>();
            }
            audio.PlayOneShot(CreateAudioPing());

            // Show feedback toast on screen
            ShowToast($"+1 Gaze recorded for {machineName}!", true);
        }

        private void UpdateSessionHUD()
        {
            if (sessionStatsText != null)
            {
                sessionStatsText.text = $"<b>AR SESSION STATISTICS</b>\n\n" +
                                       $"  CNC Looks: <color=#00e6ff><b>{cncCount}</b></color>\n" +
                                       $"  Robot Arm: <color=#00e6ff><b>{robotArmCount}</b></color>\n" +
                                       $"  Watt Engine: <color=#00e6ff><b>{wattEngineCount}</b></color>";
            }
        }

        private void SetupSyncButton()
        {
            if (customSyncButton != null)
            {
                // Hook up the custom button in your hierarchy automatically!
                customSyncButton.onClick.RemoveListener(OnSyncButtonClick); // Avoid duplicates
                customSyncButton.onClick.AddListener(OnSyncButtonClick);

                // Find text inside custom button
                syncButtonText = customSyncButton.GetComponentInChildren<Text>();
                Debug.Log("[GazeTracker] Successfully bound custom Scene button to Gaze Sync Action!", customSyncButton);
            }
            else
            {
                // Fallback: Spawn our premium floating Sync button in the bottom-right corner automatically
                SpawnDynamicSyncButton();
            }
        }

        public void OnSyncButtonClick()
        {
            if (isSyncing) return;

            if (cncCount == 0 && robotArmCount == 0 && wattEngineCount == 0)
            {
                ShowToast("No gaze data recorded to sync yet!", false);
                return;
            }

            if (string.IsNullOrEmpty(googleAppsScriptUrl))
            {
                ShowToast("Setup Error: Apps Script URL is empty!", false);
                Debug.LogError("[GazeTracker] Google Apps Script URL is empty! Assign it in the Inspector on the Main Camera.");
                return;
            }

            StartCoroutine(UploadSessionData());
        }

        private IEnumerator UploadSessionData()
        {
            isSyncing = true;
            
            // Disable buttons and update status text
            string originalText = syncButtonText != null ? syncButtonText.text : "SEND";
            if (syncButtonText != null) syncButtonText.text = "SYNCING...";
            if (customSyncButton != null) customSyncButton.interactable = false;
            if (dynamicSyncButton != null) dynamicSyncButton.interactable = false;

            // Build payload mapping exact column headers
            string json = "{" +
                          $"\"CNC\": {cncCount}," +
                          $"\"Robot Arm\": {robotArmCount}," +
                          $"\"Watt Engine\": {wattEngineCount}" +
                          "}";

            UnityWebRequest request = new UnityWebRequest(googleAppsScriptUrl, "POST");
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Debug.Log($"[GazeTracker] Synced batch counts successfully! Response: {request.downloadHandler.text}");
                ShowToast("✓ Session synced to Google Sheets!", true);
                
                // Clear local counts after successful sync
                cncCount = 0;
                robotArmCount = 0;
                wattEngineCount = 0;
                UpdateSessionHUD();
            }
            else
            {
                Debug.LogError($"[GazeTracker] Sync Failed: {request.error}. Details: {request.downloadHandler.text}");
                ShowToast("✗ Connection Error: Failed to sync", false);
            }

            isSyncing = false;
            if (syncButtonText != null) syncButtonText.text = originalText;
            if (customSyncButton != null) customSyncButton.interactable = true;
            if (dynamicSyncButton != null) dynamicSyncButton.interactable = true;
        }

        private void ShowToast(string message, bool isSuccess)
        {
            if (toastCoroutine != null)
            {
                StopCoroutine(toastCoroutine);
            }
            toastCoroutine = StartCoroutine(AnimateToast(message, isSuccess));
        }

        private IEnumerator AnimateToast(string message, bool isSuccess)
        {
            if (toastText != null && toastCG != null)
            {
                toastText.text = message;
                toastText.color = isSuccess ? successColor : Color.red;

                float duration = 0.25f;
                float elapsed = 0.0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    toastCG.alpha = Mathf.Lerp(0.0f, 1.0f, elapsed / duration);
                    yield return null;
                }
                toastCG.alpha = 1.0f;

                yield return new WaitForSeconds(2.0f);

                elapsed = 0.0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    toastCG.alpha = Mathf.Lerp(1.0f, 0.0f, elapsed / duration);
                    yield return null;
                }
                toastCG.alpha = 0.0f;
            }
        }

        private void UpdateHUDAnimations()
        {
            float progress = currentTarget != null ? Mathf.Clamp01(dwellTimer / requiredDwellTime) : 0.0f;

            if (reticleContainer != null)
            {
                if (currentTarget != null)
                {
                    reticleContainer.Rotate(Vector3.forward * (360.0f * Time.deltaTime * (0.2f + progress * 0.8f)));
                    float pulse = 1.0f + Mathf.Sin(Time.time * 15.0f) * 0.08f * progress;
                    reticleContainer.localScale = new Vector3(pulse, pulse, 1.0f);
                }
                else
                {
                    reticleContainer.localRotation = Quaternion.Slerp(reticleContainer.localRotation, Quaternion.identity, Time.deltaTime * 5.0f);
                    reticleContainer.localScale = Vector3.Lerp(reticleContainer.localScale, Vector3.one, Time.deltaTime * 5.0f);
                }
            }

            if (reticleProgressRing != null)
            {
                reticleProgressRing.fillAmount = progress;
                reticleProgressRing.color = Color.Lerp(accentColor * 0.5f, accentColor, progress);
            }

            if (bottomCardCG != null)
            {
                if (currentTarget != null)
                {
                    bottomCardCG.alpha = Mathf.MoveTowards(bottomCardCG.alpha, 1.0f, Time.deltaTime * 5.0f);
                    
                    if (bottomCardTitleText != null)
                        bottomCardTitleText.text = isLogged ? "LOG COMPLETED" : "INSPECTING SYSTEM";

                    if (bottomCardNameText != null && !isLogged)
                        bottomCardNameText.text = currentTarget.machineName;

                    if (bottomCardProgressBar != null)
                    {
                        bottomCardProgressBar.fillAmount = progress;
                        bottomCardProgressBar.color = isLogged ? successColor : accentColor;
                    }
                }
                else
                {
                    bottomCardCG.alpha = Mathf.MoveTowards(bottomCardCG.alpha, 0.0f, Time.deltaTime * 4.0f);
                }
            }
        }

        #region Dynamic Canvas HUD Construction

        private void CreateDynamicARHUD()
        {
            // Canvas setup
            hudCanvasInstance = new GameObject("AR_GazeTracker_HUD");
            Canvas canvas = hudCanvasInstance.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 99;

            CanvasScaler scaler = hudCanvasInstance.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            hudCanvasInstance.AddComponent<GraphicRaycaster>();

            CanvasGroup hudCG = hudCanvasInstance.AddComponent<CanvasGroup>();
            hudCG.blocksRaycasts = true;

            // 1. Center Gaze Reticle
            GameObject reticleObj = new GameObject("Reticle");
            reticleObj.transform.SetParent(hudCanvasInstance.transform, false);
            reticleContainer = reticleObj.AddComponent<RectTransform>();
            reticleContainer.anchoredPosition = Vector2.zero;
            reticleContainer.sizeDelta = new Vector2(100, 100);

            int tickCount = 4;
            for (int i = 0; i < tickCount; i++)
            {
                GameObject tick = new GameObject($"Tick_{i}");
                tick.transform.SetParent(reticleContainer, false);
                Image tickImg = tick.AddComponent<Image>();
                tickImg.color = new Color(1, 1, 1, 0.6f);
                
                RectTransform tickRT = tick.GetComponent<RectTransform>();
                float angle = (i * 360.0f / tickCount) * Mathf.Deg2Rad;
                tickRT.anchoredPosition = new Vector2(Mathf.Cos(angle) * 35.0f, Mathf.Sin(angle) * 35.0f);
                tickRT.sizeDelta = (i % 2 == 0) ? new Vector2(4, 12) : new Vector2(12, 4);
                tickRT.localRotation = Quaternion.Euler(0, 0, i * 90.0f);
            }

            GameObject progressRingObj = new GameObject("ProgressRing");
            progressRingObj.transform.SetParent(reticleObj.transform, false);
            reticleProgressRing = progressRingObj.AddComponent<Image>();
            reticleProgressRing.color = accentColor;
            reticleProgressRing.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0,0,4,4), Vector2.one*0.5f);
            reticleProgressRing.type = Image.Type.Filled;
            reticleProgressRing.fillMethod = Image.FillMethod.Radial360;
            reticleProgressRing.fillOrigin = (int)Image.Origin360.Top;
            reticleProgressRing.fillAmount = 0f;
            
            RectTransform ringRT = progressRingObj.GetComponent<RectTransform>();
            ringRT.anchoredPosition = Vector2.zero;
            ringRT.sizeDelta = new Vector2(80, 80);

            GameObject dotObj = new GameObject("Dot");
            dotObj.transform.SetParent(reticleObj.transform, false);
            Image dotImg = dotObj.AddComponent<Image>();
            dotImg.color = accentColor;
            RectTransform dotRT = dotObj.GetComponent<RectTransform>();
            dotRT.anchoredPosition = Vector2.zero;
            dotRT.sizeDelta = new Vector2(6, 6);

            // 2. Inspection Progress Card
            GameObject cardObj = new GameObject("BottomCard");
            cardObj.transform.SetParent(hudCanvasInstance.transform, false);
            bottomCardCG = cardObj.AddComponent<CanvasGroup>();
            bottomCardCG.alpha = 0.0f;

            RectTransform cardRT = cardObj.AddComponent<RectTransform>();
            cardRT.anchorMin = new Vector2(0.5f, 0.0f);
            cardRT.anchorMax = new Vector2(0.5f, 0.0f);
            cardRT.pivot = new Vector2(0.5f, 0.0f);
            cardRT.anchoredPosition = new Vector2(0, 70);
            cardRT.sizeDelta = new Vector2(460, 140);

            Image cardBG = cardObj.AddComponent<Image>();
            cardBG.color = new Color(0.06f, 0.06f, 0.1f, 0.85f);
            
            GameObject borderTop = new GameObject("BorderTop");
            borderTop.transform.SetParent(cardObj.transform, false);
            Image borderTopImg = borderTop.AddComponent<Image>();
            borderTopImg.color = accentColor;
            RectTransform btRT = borderTop.GetComponent<RectTransform>();
            btRT.anchorMin = new Vector2(0, 1);
            btRT.anchorMax = new Vector2(1, 1);
            btRT.pivot = new Vector2(0.5f, 1);
            btRT.anchoredPosition = Vector2.zero;
            btRT.sizeDelta = new Vector2(0, 3);

            GameObject titleTextObj = new GameObject("TitleText");
            titleTextObj.transform.SetParent(cardObj.transform, false);
            bottomCardTitleText = titleTextObj.AddComponent<Text>();
            bottomCardTitleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bottomCardTitleText.text = "INSPECTING SYSTEM";
            bottomCardTitleText.fontSize = 13;
            bottomCardTitleText.fontStyle = FontStyle.Bold;
            bottomCardTitleText.alignment = TextAnchor.UpperLeft;
            bottomCardTitleText.color = accentColor * 0.85f;
            
            RectTransform titleRT = titleTextObj.GetComponent<RectTransform>();
            titleRT.anchorMin = new Vector2(0, 1);
            titleRT.anchorMax = new Vector2(1, 1);
            titleRT.pivot = new Vector2(0, 1);
            titleRT.anchoredPosition = new Vector2(20, -20);
            titleRT.sizeDelta = new Vector2(-40, 20);

            GameObject nameTextObj = new GameObject("NameText");
            nameTextObj.transform.SetParent(cardObj.transform, false);
            bottomCardNameText = nameTextObj.AddComponent<Text>();
            bottomCardNameText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bottomCardNameText.text = "CNC Machine";
            bottomCardNameText.fontSize = 26;
            bottomCardNameText.fontStyle = FontStyle.Bold;
            bottomCardNameText.alignment = TextAnchor.MiddleLeft;
            bottomCardNameText.color = Color.white;
            
            RectTransform nameRT = nameTextObj.GetComponent<RectTransform>();
            nameRT.anchorMin = new Vector2(0, 0.5f);
            nameRT.anchorMax = new Vector2(1, 0.5f);
            nameRT.pivot = new Vector2(0, 0.5f);
            nameRT.anchoredPosition = new Vector2(20, 5);
            nameRT.sizeDelta = new Vector2(-40, 35);

            GameObject pBarBgObj = new GameObject("ProgressBar_BG");
            pBarBgObj.transform.SetParent(cardObj.transform, false);
            Image pBarBg = pBarBgObj.AddComponent<Image>();
            pBarBg.color = new Color(1, 1, 1, 0.1f);
            
            RectTransform pbBgRT = pBarBgObj.GetComponent<RectTransform>();
            pbBgRT.anchorMin = new Vector2(0, 0);
            pbBgRT.anchorMax = new Vector2(1, 0);
            pbBgRT.pivot = new Vector2(0.5f, 0);
            pbBgRT.anchoredPosition = new Vector2(0, 20);
            pbBgRT.sizeDelta = new Vector2(-40, 6);

            GameObject pBarFillObj = new GameObject("ProgressBar_Fill");
            pBarFillObj.transform.SetParent(pBarBgObj.transform, false);
            bottomCardProgressBar = pBarFillObj.AddComponent<Image>();
            bottomCardProgressBar.color = accentColor;
            bottomCardProgressBar.type = Image.Type.Filled;
            bottomCardProgressBar.fillMethod = Image.FillMethod.Horizontal;
            bottomCardProgressBar.fillAmount = 0.0f;
            
            RectTransform pbFillRT = pBarFillObj.GetComponent<RectTransform>();
            pbFillRT.anchorMin = Vector2.zero;
            pbFillRT.anchorMax = Vector2.one;
            pbFillRT.pivot = new Vector2(0, 0.5f);
            pbFillRT.anchoredPosition = Vector2.zero;
            pbFillRT.sizeDelta = Vector2.zero;

            // 3. Floating Stats Panel (Top-Left)
            GameObject statsCard = new GameObject("StatsCard");
            statsCard.transform.SetParent(hudCanvasInstance.transform, false);
            RectTransform scRT = statsCard.AddComponent<RectTransform>();
            scRT.anchorMin = new Vector2(0, 1);
            scRT.anchorMax = new Vector2(0, 1);
            scRT.pivot = new Vector2(0, 1);
            scRT.anchoredPosition = new Vector2(40, -40);
            scRT.sizeDelta = new Vector2(280, 160);

            Image statsBG = statsCard.AddComponent<Image>();
            statsBG.color = new Color(0.06f, 0.06f, 0.1f, 0.85f);

            GameObject statsLine = new GameObject("StatsLine");
            statsLine.transform.SetParent(statsCard.transform, false);
            Image statsLineImg = statsLine.AddComponent<Image>();
            statsLineImg.color = accentColor;
            RectTransform slRT = statsLine.GetComponent<RectTransform>();
            slRT.anchorMin = new Vector2(0, 0);
            slRT.anchorMax = new Vector2(0, 1);
            slRT.pivot = new Vector2(0, 0.5f);
            slRT.anchoredPosition = Vector2.zero;
            slRT.sizeDelta = new Vector2(3, 0);

            GameObject statsTextObj = new GameObject("StatsText");
            statsTextObj.transform.SetParent(statsCard.transform, false);
            sessionStatsText = statsTextObj.AddComponent<Text>();
            sessionStatsText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            sessionStatsText.fontSize = 15;
            sessionStatsText.lineSpacing = 1.3f;
            sessionStatsText.color = Color.white;
            sessionStatsText.supportRichText = true;

            RectTransform stRT = statsTextObj.GetComponent<RectTransform>();
            stRT.anchorMin = Vector2.zero;
            stRT.anchorMax = Vector2.one;
            stRT.pivot = new Vector2(0.5f, 0.5f);
            stRT.anchoredPosition = Vector2.zero;
            stRT.sizeDelta = new Vector2(-30, -30);

            // 4. Notification Toast (Glass Pill)
            GameObject toastObj = new GameObject("ToastMessage");
            toastObj.transform.SetParent(hudCanvasInstance.transform, false);
            toastCG = toastObj.AddComponent<CanvasGroup>();
            toastCG.alpha = 0.0f;

            RectTransform toastRT = toastObj.AddComponent<RectTransform>();
            toastRT.anchorMin = new Vector2(0.5f, 1.0f);
            toastRT.anchorMax = new Vector2(0.5f, 1.0f);
            toastRT.pivot = new Vector2(0.5f, 1.0f);
            toastRT.anchoredPosition = new Vector2(0, -70);
            toastRT.sizeDelta = new Vector2(420, 50);

            Image toastBG = toastObj.AddComponent<Image>();
            toastBG.color = new Color(0.04f, 0.04f, 0.07f, 0.95f);

            GameObject toastLine = new GameObject("ToastLine");
            toastLine.transform.SetParent(toastObj.transform, false);
            Image toastLineImg = toastLine.AddComponent<Image>();
            toastLineImg.color = successColor;
            RectTransform tlRT = toastLine.GetComponent<RectTransform>();
            tlRT.anchorMin = new Vector2(0, 0);
            tlRT.anchorMax = new Vector2(1, 0);
            tlRT.pivot = new Vector2(0.5f, 0);
            tlRT.anchoredPosition = Vector2.zero;
            tlRT.sizeDelta = new Vector2(0, 2);

            GameObject toastTextObj = new GameObject("ToastText");
            toastTextObj.transform.SetParent(toastObj.transform, false);
            toastText = toastTextObj.AddComponent<Text>();
            toastText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            toastText.text = "✓ Gaze recorded!";
            toastText.fontSize = 15;
            toastText.fontStyle = FontStyle.Bold;
            toastText.alignment = TextAnchor.MiddleCenter;
            toastText.color = successColor;

            RectTransform ttRT = toastTextObj.GetComponent<RectTransform>();
            ttRT.anchorMin = Vector2.zero;
            ttRT.anchorMax = Vector2.one;
            ttRT.pivot = new Vector2(0.5f, 0.5f);
            ttRT.anchoredPosition = Vector2.zero;
            ttRT.sizeDelta = Vector2.zero;
        }

        private void SpawnDynamicSyncButton()
        {
            // Spawn dynamic floating button in bottom-right corner as a fallback
            GameObject syncButtonObj = new GameObject("SyncButton");
            syncButtonObj.transform.SetParent(hudCanvasInstance.transform, false);
            RectTransform sbRT = syncButtonObj.AddComponent<RectTransform>();
            sbRT.anchorMin = new Vector2(1, 0);
            sbRT.anchorMax = new Vector2(1, 0);
            sbRT.pivot = new Vector2(1, 0);
            sbRT.anchoredPosition = new Vector2(-40, 40);
            sbRT.sizeDelta = new Vector2(220, 60);

            Image sbImg = syncButtonObj.AddComponent<Image>();
            sbImg.color = new Color(0.06f, 0.06f, 0.1f, 0.95f);

            GameObject buttonHighlight = new GameObject("ButtonHighlight");
            buttonHighlight.transform.SetParent(syncButtonObj.transform, false);
            Image bhImg = buttonHighlight.AddComponent<Image>();
            bhImg.color = successColor;
            RectTransform bhRT = buttonHighlight.GetComponent<RectTransform>();
            bhRT.anchorMin = new Vector2(0, 0);
            bhRT.anchorMax = new Vector2(1, 0);
            bhRT.pivot = new Vector2(0.5f, 0);
            bhRT.anchoredPosition = Vector2.zero;
            bhRT.sizeDelta = new Vector2(0, 3);

            dynamicSyncButton = syncButtonObj.AddComponent<Button>();
            dynamicSyncButton.onClick.AddListener(OnSyncButtonClick);

            GameObject sbTextObj = new GameObject("SyncButtonText");
            sbTextObj.transform.SetParent(syncButtonObj.transform, false);
            syncButtonText = sbTextObj.AddComponent<Text>();
            syncButtonText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            syncButtonText.text = "SYNC TO SHEET";
            syncButtonText.fontSize = 16;
            syncButtonText.fontStyle = FontStyle.Bold;
            syncButtonText.alignment = TextAnchor.MiddleCenter;
            syncButtonText.color = successColor;

            RectTransform sbtRT = sbTextObj.GetComponent<RectTransform>();
            sbtRT.anchorMin = Vector2.zero;
            sbtRT.anchorMax = Vector2.one;
            sbtRT.pivot = new Vector2(0.5f, 0.5f);
            sbtRT.anchoredPosition = Vector2.zero;
            sbtRT.sizeDelta = Vector2.zero;
        }

        private AudioClip CreateAudioPing()
        {
            int frequency = 44100;
            float duration = 0.15f;
            int sampleLength = (int)(frequency * duration);
            float[] samples = new float[sampleLength];

            for (int i = 0; i < sampleLength; i++)
            {
                float t = (float)i / frequency;
                float envelope = Mathf.Exp(-t * 15.0f);
                samples[i] = (Mathf.Sin(2 * Mathf.PI * 1200.0f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 2400.0f * t) * 0.3f) * envelope;
            }

            AudioClip clip = AudioClip.Create("GazePing", sampleLength, 1, frequency, false);
            clip.SetData(samples, 0);
            return clip;
        }

        #endregion
    }
}
