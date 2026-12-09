using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AudioBugs.Tutorial
{
    public sealed class LabPanel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public DesktopLab lab;
        public TMP_Text statusText;
        public TMP_Text collectionText;
        public Image captureFill;
        public InputActionProperty toggleCollection;
        public GameObject mainPage;
        public GameObject collectionPage;
        public GameObject recyclePage;
        public Button confirmButton;
        public VariantCatalog catalog;
        public Transform cardRoot;
        public CollectionCard cardPrefab;
        public GameObject detailPanel;
        public CollectionCard detailCard;
        private string cardsKey;
        private bool collectionOpen;
        private bool ownsToggleAction;
        private int lastCount;
        private bool lastTutorialCapture;
        private int selectedVariant = -1;
        private float successRemaining;
        private GameRules displayedRules;
        private readonly HashSet<int> pointers = new HashSet<int>();

        private void Update()
        {
            if (lab == null) return;
            var rules = lab.Rules;
            if (!ReferenceEquals(displayedRules, rules)) {
                displayedRules = rules;
                collectionOpen = false;
                selectedVariant = -1;
                lastCount = rules.Collected.Count;
                lastTutorialCapture = rules.TutorialCaptured;
                successRemaining = 0f;
                ClearHover();
            }
            var target = lab.ProgressTarget;
            if (rules.Collected.Count > lastCount || (rules.TutorialCaptured && !lastTutorialCapture))
                successRemaining = .6f;
            lastCount = rules.Collected.Count;
            lastTutorialCapture = rules.TutorialCaptured;
            if (lab.CanInteract) successRemaining = Mathf.Max(0, successRemaining - Time.deltaTime);
            if (captureFill != null) captureFill.fillAmount = successRemaining > 0 ? 1f : target?.CaptureProgress ?? 0f;
            if (statusText != null) {
                statusText.text = target == null ? "" : $"{Name(target.Variant)} {Code(target.Variant)}";
                if (target?.ScanComplete == true) statusText.text += "\n掃描完成 100%";
            }
            bool recycle = rules.CanRecycle && rules.StationVisited;
            bool holdingCatcher = rules.Phase == GamePhase.Tutorial || rules.Phase == GamePhase.Active || rules.Phase == GamePhase.Return;
            if (!holdingCatcher || recycle) { collectionOpen = false; selectedVariant = -1; }
            bool togglePressed = lab.useExternalPose ? toggleCollection.action?.WasPressedThisFrame() == true
                : lab.showDeveloperPanel && Keyboard.current?.cKey.wasPressedThisFrame == true;
            if (holdingCatcher && !recycle && lab.CanInteract && togglePressed) {
                collectionOpen = !collectionOpen;
                selectedVariant = -1;
                if (!collectionOpen) ClearHover();
            }
            bool showCollection = holdingCatcher && collectionOpen && !recycle;
            if (showCollection) UpdateCollection(rules);
            if (mainPage != null) mainPage.SetActive(holdingCatcher && !recycle);
            if (collectionPage != null) collectionPage.SetActive(showCollection);
            if (detailPanel != null) detailPanel.SetActive(showCollection && selectedVariant >= 0);
            if (recyclePage != null) recyclePage.SetActive(recycle);
            if (confirmButton != null) confirmButton.interactable = recycle && lab.CanInteract;
            lab.uiBusy = pointers.Count > 0;
        }

        private void UpdateCollection(GameRules rules)
        {
            string key = string.Join(",", rules.Collected);
            if (cardsKey == key) return;
            cardsKey = key;
            bool showCards = catalog != null && cardRoot != null && cardPrefab != null;
            if (showCards) {
                foreach (Transform child in cardRoot) Destroy(child.gameObject);
                foreach (int index in Enumerable.Range(0, GameRules.VariantSlotCount)
                    .Where(GameRules.IsCurrentVariant).OrderBy(Code)) {
                    var card = Instantiate(cardPrefab, cardRoot);
                    card.Show(catalog, index, rules.Collected.Contains(index));
                    if (card.openButton != null) card.openButton.onClick.AddListener(() => OpenDetail(index));
                }
            }
            if (collectionText != null)
                collectionText.text = showCards ? "" : $"已收集 {rules.Collected.Count}／{GameRules.CurrentVariantCount}";
            if (detailCard != null && catalog != null && selectedVariant >= 0)
                detailCard.Show(catalog, selectedVariant, rules.Collected.Contains(selectedVariant));
        }

        private static string Code(int variant) => GameRules.VariantCode(variant);
        private string Name(int variant) => catalog != null ? catalog.Name(variant) : VariantCatalog.DefaultName(variant);
        public void CloseDetail() { selectedVariant = -1; ClearHover(); }
        private void OpenDetail(int index)
        {
            if (!collectionOpen || !lab.CanInteract || detailCard == null) return;
            selectedVariant = index;
            detailCard.Show(catalog, index, lab.Rules.Collected.Contains(index));
        }
        public void ConfirmRecycle() { lab.ConfirmRecycle(); }
        public void StartSession() { lab.BeginSession(); }
        public void CompleteRepair() { lab.CompleteRepair(); }
        public void ClearHover() { pointers.Clear(); if (lab != null) lab.uiBusy = false; }
        public void OnPointerEnter(PointerEventData data) { pointers.Add(data.pointerId); }
        public void OnPointerExit(PointerEventData data) { pointers.Remove(data.pointerId); }
        private void OnEnable()
        {
            var action = toggleCollection.action;
            if (action != null && !action.enabled) { action.Enable(); ownsToggleAction = true; }
        }
        private void OnDisable()
        {
            if (ownsToggleAction) toggleCollection.action?.Disable();
            ownsToggleAction = false;
            ClearHover();
        }
    }
}
