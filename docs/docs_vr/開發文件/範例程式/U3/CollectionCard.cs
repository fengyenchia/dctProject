using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace AudioBugs.Tutorial
{
    public sealed class CollectionCard : MonoBehaviour
    {
        public Image icon;
        public TMP_Text title, source;
        public TMP_Text collectionState;
        public Button openButton;
        public Material mutedIconMaterial;
        public void Show(VariantCatalog catalog, int index, bool collected = true) {
            title.text = catalog.Name(index);
            if (source != null) source.text = catalog.Source(index);
            if (collectionState != null) collectionState.text = collected ? "已收集" : "未收集";
            icon.sprite = catalog.Get(index)?.icon;
            icon.enabled = icon.sprite != null;
            icon.material = collected ? null : mutedIconMaterial;
            icon.color = collected ? Color.white : new Color(.75f, .75f, .75f);
        }
    }
}
