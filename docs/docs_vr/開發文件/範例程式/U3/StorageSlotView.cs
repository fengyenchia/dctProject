using UnityEngine;

namespace AudioBugs.Tutorial
{
    // U3: one illuminated cell per collected group (0-5).
    public sealed class StorageSlotView : MonoBehaviour
    {
        public DesktopLab lab;
        public GameObject[] filledCells = new GameObject[5];
        private void Update()
        {
            if (lab == null) return;
            int count = lab.Rules.Collected.Count;
            for (int i = 0; i < filledCells.Length; i++)
                if (filledCells[i] != null) filledCells[i].SetActive(i < count);
        }
    }
}
