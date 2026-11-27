using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using System;

namespace DependencyGraph
{
    public class DependencyGraphWindow : EditorWindow
    {
        private DependencyGraphView graphView;
        private bool isUMLMode = false;

        [MenuItem("Tools/Dependency Graph")]
        public static void OpenWindow()
        {
            var window = GetWindow<DependencyGraphWindow>("Dependency Graph");
            window.Show();
        }

        private void OnEnable()
        {
            // 1. ツールバーの作成
            var toolbar = new Toolbar();

            // ご要望の「表示モード：UML | 切り替える」形式のボタン
            var modeButton = new Button();
            Action updateButtonText = () =>
            {
                string modeName = isUMLMode ? "UML" : "データフロー";
                modeButton.text = $"表示モード：{modeName} | 切り替える";
            };

            updateButtonText(); // 初期テキスト設定

            modeButton.clicked += () =>
            {
                isUMLMode = !isUMLMode;
                updateButtonText();
                RefreshGraph();
            };

            // 再読み込みボタンも念のため追加
            var refreshButton = new Button(() => RefreshGraph()) { text = "再読み込み" };

            toolbar.Add(modeButton);
            toolbar.Add(new ToolbarSpacer() { flex = true }); // 右寄せのためのスペーサー
            toolbar.Add(refreshButton);
            rootVisualElement.Add(toolbar);

            // 2. グラフビューの作成
            graphView = new DependencyGraphView
            {
                style = { flexGrow = 1 }
            };
            rootVisualElement.Add(graphView);

            RefreshGraph();
        }

        private void RefreshGraph()
        {
            graphView.ClearGraph();
            graphView.GenerateGraph(isUMLMode);
        }
    }
}
