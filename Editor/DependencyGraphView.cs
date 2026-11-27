using UnityEditor;
using UnityEngine.UIElements;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;

namespace DependencyGraph
{
    public class DependencyGraphView : GraphView
    {
        public DependencyGraphView()
        {
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
        }

        public void ClearGraph()
        {
            var elements = graphElements.ToList();
            DeleteElements(elements);
        }

        public void GenerateGraph(bool isUMLMode)
        {
            string[] guids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" });
            var typeNodeMap = new Dictionary<Type, Node>();

            // フィルター（除外するフォルダ名）
            string[] ignoreKeywords = new string[] { "/Plugins/", "/Editor/", "/ThirdParty/" };

            // ノードの生成
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                bool shouldIgnore = false;
                foreach (var keyword in ignoreKeywords)
                {
                    if (path.Contains(keyword)) { shouldIgnore = true; break; }
                }
                if (shouldIgnore) continue;

                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                Type type = script.GetClass();
                if (type == null) continue;

                var node = new Node { title = type.Name };

                var inputPort = node.InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
                inputPort.portName = "In";
                node.inputContainer.Add(inputPort);

                var outputPort = node.InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Multi, typeof(bool));
                outputPort.portName = "Out";
                node.outputContainer.Add(outputPort);

                node.RefreshExpandedState();
                node.RefreshPorts();

                AddElement(node);
                typeNodeMap[type] = node;
            }

            // 線の生成
            foreach (var kvp in typeNodeMap)
            {
                Type type = kvp.Key;
                Node sourceNode = kvp.Value;

                FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

                foreach (var field in fields)
                {
                    Type fieldType = field.FieldType;
                    if (fieldType.IsArray) fieldType = fieldType.GetElementType();
                    else if (fieldType.IsGenericType && fieldType.GetGenericTypeDefinition() == typeof(List<>))
                        fieldType = fieldType.GetGenericArguments()[0];

                    if (typeNodeMap.TryGetValue(fieldType, out Node targetNode))
                    {
                        if (sourceNode == targetNode) continue;

                        var sourceOutPort = sourceNode.outputContainer[0] as Port;
                        var sourceInPort = sourceNode.inputContainer[0] as Port;
                        var targetOutPort = targetNode.outputContainer[0] as Port;
                        var targetInPort = targetNode.inputContainer[0] as Port;

                        Edge edge = isUMLMode
                            ? sourceOutPort.ConnectTo(targetInPort)
                            : targetOutPort.ConnectTo(sourceInPort);

                        AddElement(edge);
                    }
                }
            }

            // 最後に自動整列アルゴリズムを実行
            ApplyAutoLayout();
        }

        // ========== ここから自動整列（Auto Layout）のアルゴリズム ==========
        private void ApplyAutoLayout()
        {
            var nodes = graphElements.ToList().OfType<Node>().ToList();
            var edges = graphElements.ToList().OfType<Edge>().ToList();

            if (nodes.Count == 0) return;

            var outgoingEdges = new Dictionary<Node, List<Node>>();
            var inDegree = new Dictionary<Node, int>();

            foreach (var node in nodes)
            {
                outgoingEdges[node] = new List<Node>();
                inDegree[node] = 0;
            }

            // ノード間の繋がりを解析
            foreach (var edge in edges)
            {
                if (edge.output.node is Node from && edge.input.node is Node to)
                {
                    outgoingEdges[from].Add(to);
                    inDegree[to]++;
                }
            }

            // 入力が0のノード（一番左に来るべきルートノード）を特定
            var roots = nodes.Where(n => inDegree[n] == 0).ToList();

            // 循環参照しかなくルートがない場合の安全策
            if (roots.Count == 0) roots.Add(nodes[0]);

            var nodeDepths = new Dictionary<Node, int>();
            foreach (var node in nodes) nodeDepths[node] = 0;

            // 各ノードの深さ（X軸の階層）を再帰的に計算
            foreach (var root in roots)
            {
                CalculateDepth(root, 0, outgoingEdges, nodeDepths, new HashSet<Node>());
            }

            // 階層ごとにノードをグループ分け
            var depthGroups = new Dictionary<int, List<Node>>();
            foreach (var kvp in nodeDepths)
            {
                int depth = kvp.Value;
                if (!depthGroups.ContainsKey(depth)) depthGroups[depth] = new List<Node>();
                depthGroups[depth].Add(kvp.Key);
            }

            // 座標の適用（間隔の設定）
            float xOffset = 250f; // 横の間隔
            float yOffset = 100f; // 縦の間隔

            foreach (var kvp in depthGroups)
            {
                int depth = kvp.Key;
                var layerNodes = kvp.Value;

                // 縦の配置を中央揃えにするための計算
                float startY = -((layerNodes.Count - 1) * yOffset) / 2f;

                for (int i = 0; i < layerNodes.Count; i++)
                {
                    var node = layerNodes[i];
                    float x = depth * xOffset;
                    float y = startY + (i * yOffset);
                    node.SetPosition(new Rect(x, y, 150, 80));
                }
            }
        }

        private void CalculateDepth(Node current, int currentDepth, Dictionary<Node, List<Node>> outgoing, Dictionary<Node, int> depths, HashSet<Node> visited)
        {
            // 循環参照（A -> B -> A）による無限ループを防ぐ
            if (visited.Contains(current)) return;
            visited.Add(current);

            bool isDeeper = currentDepth > depths[current];
            if (isDeeper)
            {
                depths[current] = currentDepth;
            }

            // より深い階層を発見したか、初回訪問時のみ子ノードを探索
            if (isDeeper || currentDepth == 0)
            {
                foreach (var child in outgoing[current])
                {
                    CalculateDepth(child, depths[current] + 1, outgoing, depths, visited);
                }
            }

            visited.Remove(current);
        }
    }
}