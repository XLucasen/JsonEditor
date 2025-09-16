using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Button = System.Windows.Controls.Button;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using Orientation = System.Windows.Controls.Orientation;
using Path = System.IO.Path;
using TextBox = System.Windows.Controls.TextBox;

namespace JsonEditor
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private string CurrentFilePath = string.Empty;
        private JToken CurrentJsonData = null;
        private TreeNodeItem SelectedTreeNode = null;
        private string LanguageDirectory = "Language";

        public MainWindow()
        {
            InitializeComponent();
            InitializeApplication();
        }

        private void InitializeApplication()
        {
            // 设置默认语言目录
            TxtLanguageDir.Text = LanguageDirectory;
            
            // 刷新文件列表
            RefreshFileList();
            
            // 绑定树形视图选择事件
            TreeViewJson.SelectedItemChanged += TreeViewJson_SelectedItemChanged;
            
            // 初始化语言设置
            UpdateLanguageSetting();
            
            UpdateStatus("应用程序已初始化");
        }

        private void RefreshFileList()
        {
            try
            {
                CmbFiles.Items.Clear();
                
                string dirPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, TxtLanguageDir.Text);
                if (Directory.Exists(dirPath))
                {
                    var jsonFiles = Directory.GetFiles(dirPath, "*.json")
                        .Select(f => Path.GetFileNameWithoutExtension(f))
                        .OrderBy(f => f)
                        .ToList();
                    
                    foreach (var fileName in jsonFiles)
                    {
                        CmbFiles.Items.Add(fileName);
                    }
                    
                    if (CmbFiles.Items.Count > 0)
                    {
                        CmbFiles.SelectedIndex = 0;
                    }
                }
                else
                {
                    UpdateStatus($"目录不存在: {dirPath}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"刷新文件列表失败: {ex.Message}");
            }
        }

        private void LoadJsonFile(string fileName)
        {
            try
            {
                string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, TxtLanguageDir.Text, $"{fileName}.json");
                
                if (File.Exists(filePath))
                {
                    string jsonContent = File.ReadAllText(filePath, Encoding.UTF8);
                    CurrentJsonData = JToken.Parse(jsonContent);
                    CurrentFilePath = filePath;
                    
                    BuildTreeView(CurrentJsonData);
                    UpdateFileInfo(filePath);
                    UpdateStatus($"已加载文件: {fileName}");
                }
                else
                {
                    UpdateStatus($"文件不存在: {filePath}");
                }
            }
            catch (Exception ex)
            {
                UpdateStatus($"加载文件失败: {ex.Message}");
                MessageBox.Show($"加载文件失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BuildTreeView(JToken jsonData)
        {
            TreeViewJson.Items.Clear();
            
            if (jsonData is JObject jsonObject)
            {
                foreach (var property in jsonObject.Properties())
                {
                    var node = CreateTreeNode(property.Name, property.Value, false);
                    TreeViewJson.Items.Add(node);
                }
            }
            else if (jsonData is JArray jsonArray)
            {
                for (int i = 0; i < jsonArray.Count; i++)
                {
                    var node = CreateTreeNode($"[{i}]", jsonArray[i], false);
                    TreeViewJson.Items.Add(node);
                }
            }
        }

        private TreeNodeItem CreateTreeNode(string name, JToken value, bool isSelected = false)
        {
            // 创建节点标题，对于有值的节点显示名称和值
            var header = CreateNodeHeader(name, value, isSelected);
            
            var node = new TreeNodeItem
            {
                Header = header,
                Tag = value,
                NodeName = name,
                NodeValue = value
            };

            if (value is JObject obj)
            {
                foreach (var prop in obj.Properties())
                {
                    var childNode = CreateTreeNode(prop.Name, prop.Value, isSelected);
                    node.Items.Add(childNode);
                }
            }
            else if (value is JArray arr)
            {
                for (int i = 0; i < arr.Count; i++)
                {
                    var childNode = CreateTreeNode($"[{i}]", arr[i], isSelected);
                    node.Items.Add(childNode);
                }
            }

            return node;
        }

        private object CreateNodeHeader(string name, JToken value, bool isSelected = false)
        {
            // 如果节点有值且不是对象类型，则在名称后显示值
            if (value is JValue jValue && jValue.Type != JTokenType.Null)
            {
                string valueString = jValue.ToString();
                string fullHeader = $"{name}: {valueString}";
                
                // 限制在64字符以内
                if (fullHeader.Length <= 64)
                {
                    return CreateColoredHeader(name, valueString, isSelected);
                }
                else
                {
                    // 如果超过64字符，截断值部分
                    int maxValueLength = 64 - name.Length - 3; // 3是": "的长度
                    if (maxValueLength > 0)
                    {
                        string truncatedValue = valueString.Substring(0, maxValueLength) + "...";
                        return CreateColoredHeader(name, truncatedValue, isSelected);
                    }
                    else
                    {
                        // 如果名称本身就超过64字符，只显示名称
                        string displayName = name.Length <= 64 ? name : name.Substring(0, 61) + "...";
                        return CreateColoredHeader(displayName, "", isSelected);
                    }
                }
            }
            
            // 对于对象、数组或空值，只显示名称
            return CreateColoredHeader(name, "", isSelected);
        }

        private static object CreateColoredHeader(string name, string value, bool isSelected = false)
        {
            if (string.IsNullOrEmpty(value))
            {
                // 只显示名称
                var color = isSelected ? Colors.White : Colors.Blue;
                return new TextBlock
                {
                    Text = name,
                    Foreground = new SolidColorBrush(color),
                    FontWeight = FontWeights.Normal
                };
            }
            else
            {
                // 显示名称和值
                var textBlock = new TextBlock();
                
                var nameColor = isSelected ? Colors.White : Colors.Red;
                var valueColor = isSelected ? Colors.LightYellow : Colors.Gray;
                var separatorColor = isSelected ? Colors.White : Colors.Black;
                
                var nameRun = new Run(name)
                {
                    Foreground = new SolidColorBrush(nameColor),
                    FontWeight = FontWeights.Normal
                };
                
                var separatorRun = new Run(": ")
                {
                    Foreground = new SolidColorBrush(separatorColor),
                    FontWeight = FontWeights.Normal
                };
                
                var valueRun = new Run(value)
                {
                    Foreground = new SolidColorBrush(valueColor),
                    FontWeight = FontWeights.Normal
                };
                
                textBlock.Inlines.Add(nameRun);
                textBlock.Inlines.Add(separatorRun);
                textBlock.Inlines.Add(valueRun);
                
                return textBlock;
            }
        }

        private void UpdateFileInfo(string filePath)
        {
            try
            {
                var fileInfo = new FileInfo(filePath);
                TxtFileInfo.Text = $"文件名: {fileInfo.Name}\n" +
                                   $"大小: {fileInfo.Length} 字节\n" +
                                   $"修改时间: {fileInfo.LastWriteTime}\n" +
                                   $"创建时间: {fileInfo.CreationTime}";
            }
            catch
            {
                TxtFileInfo.Text = "无法获取文件信息";
            }
        }

        private void UpdateStatus(string message)
        {
            TxtStatus.Text = message;
        }

        // 事件处理方法
        private void BtnBrowseDir_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择语言文件目录",
                ShowNewFolderButton = true
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TxtLanguageDir.Text = dialog.SelectedPath;
                LanguageDirectory = dialog.SelectedPath;
                RefreshFileList();
            }
        }

        private void BtnRefreshFiles_Click(object sender, RoutedEventArgs e)
        {
            RefreshFileList();
        }

        private void CmbFiles_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbFiles.SelectedItem != null)
            {
                LoadJsonFile(CmbFiles.SelectedItem.ToString());
                
                // 更新设置语言TextBox
                UpdateLanguageSetting();
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveCurrentFile();
        }

        private void BtnReload_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(CurrentFilePath))
            {
                LoadJsonFile(Path.GetFileNameWithoutExtension(CurrentFilePath));
            }
        }

        private void TreeViewJson_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (TreeViewJson.SelectedItem is TreeNodeItem selectedNode)
            {
                SelectedTreeNode = selectedNode;
                UpdateNodeProperties(selectedNode);
            }
            else
            {
                // 如果没有选中节点，清空选择
                SelectedTreeNode = null;
                ClearNodeProperties();
            }
            
            // 刷新所有节点的标题以反映选择状态变化
            RefreshAllNodeHeaders();
        }

        private void TreeViewJson_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement element)
            {
                var treeViewItem = FindAncestor<TreeViewItem>(element);
                if (treeViewItem != null)
                {
                    // 右键点击时自动选中该节点
                    treeViewItem.IsSelected = true;
                    
                    // 直接转换为TreeNodeItem，因为TreeNodeItem继承自TreeViewItem
                    SelectedTreeNode = treeViewItem as TreeNodeItem;
                    
                    // 确保右键菜单项根据当前选择状态启用/禁用
                    UpdateContextMenuState();
                    
                    // 更新节点属性显示
                    if (SelectedTreeNode != null)
                    {
                        UpdateNodeProperties(SelectedTreeNode);
                    }
                }
            }
        }

        private void UpdateContextMenuState()
        {
            // 右键菜单项的状态管理
            if (SelectedTreeNode != null)
            {
                // 根据节点类型启用/禁用复制菜单项
                bool canCopyValue = SelectedTreeNode.NodeValue is JValue jValue && jValue.Type != JTokenType.Null;
                
                // 复制值菜单项只在有值的节点上启用
                MenuItemCopyValue.IsEnabled = canCopyValue;
                
                // 其他复制菜单项在所有节点上都可以启用
                MenuItemCopyNodePath.IsEnabled = true;
                MenuItemCopyGetFormat.IsEnabled = true;
                MenuItemCopyLFormat.IsEnabled = true;
                MenuItemCopyLangFormat.IsEnabled = true;
                
                // 整个复制分组菜单项始终启用
                MenuItemCopyGroup.IsEnabled = true;
            }
            else
            {
                // 没有选中节点时，禁用所有复制菜单项
                MenuItemCopyValue.IsEnabled = false;
                MenuItemCopyNodePath.IsEnabled = false;
                MenuItemCopyGetFormat.IsEnabled = false;
                MenuItemCopyLFormat.IsEnabled = false;
                MenuItemCopyLangFormat.IsEnabled = false;
                MenuItemCopyGroup.IsEnabled = false;
            }
            
            // 调试：显示当前选择状态
            DebugSelectionState();
        }

        // 验证右键菜单的上下文
        private bool ValidateContextMenuContext()
        {
            return SelectedTreeNode != null;
        }

        // 调试方法：显示当前选择状态
        private void DebugSelectionState()
        {
            string debugInfo = $"当前选择状态:\n";
            debugInfo += $"SelectedTreeNode: {(SelectedTreeNode != null ? SelectedTreeNode.NodeName : "null")}\n";
            debugInfo += $"TreeViewJson.SelectedItem: {(TreeViewJson.SelectedItem != null ? "有选中项" : "无选中项")}\n";
            debugInfo += $"TreeViewJson.Items.Count: {TreeViewJson.Items.Count}";
            
            UpdateStatus(debugInfo);
        }

        // 刷新树形视图所有节点的标题显示
        private void RefreshAllNodeHeaders()
        {
            foreach (TreeNodeItem node in TreeViewJson.Items)
            {
                RefreshNodeHeaderRecursive(node);
            }
            TreeViewJson.Items.Refresh();
        }

        // 递归刷新节点标题
        private void RefreshNodeHeaderRecursive(TreeNodeItem node)
        {
            // 更新当前节点的标题，检查是否为选中状态
            bool isSelected = node == SelectedTreeNode;
            node.Header = CreateNodeHeader(node.NodeName, node.NodeValue, isSelected);
            
            // 递归更新子节点
            foreach (TreeNodeItem childNode in node.Items)
            {
                RefreshNodeHeaderRecursive(childNode);
            }
        }

        private void UpdateNodeProperties(TreeNodeItem node)
        {
            TxtNodeName.Text = node.NodeName;
            TxtNodeType.Text = GetNodeTypeName(node.NodeValue);
            TxtNodeValue.Text = GetNodeValueString(node.NodeValue);
            
            // 自动填充调用方法TextBox
            UpdateMethodTextBoxes(node);
        }

        private string GetNodeTypeName(JToken token)
        {
            if (token is JObject) return "对象";
            if (token is JArray) return "数组";
            if (token is JValue value)
            {
                if (value.Type == JTokenType.String) return "字符串";
                if (value.Type == JTokenType.Integer) return "整数";
                if (value.Type == JTokenType.Float) return "浮点数";
                if (value.Type == JTokenType.Boolean) return "布尔值";
                if (value.Type == JTokenType.Null) return "空值";
            }
            return "未知";
        }

        private string GetNodeValueString(JToken token)
        {
            if (token is JValue value)
            {
                return value.ToString();
            }
            return string.Empty;
        }

        private void BtnUpdateValue_Click(object sender, RoutedEventArgs e)
        {
            if (SelectedTreeNode != null && SelectedTreeNode.NodeValue is JValue)
            {
                try
                {
                    // 根据原始值的类型来创建新值，而不是强制解析为JSON
                    var originalValue = SelectedTreeNode.NodeValue as JValue;
                    JToken newValue;
                    
                    switch (originalValue.Type)
                    {
                        case JTokenType.String:
                            newValue = new JValue(TxtNodeValue.Text);
                            break;
                        case JTokenType.Integer:
                            if (int.TryParse(TxtNodeValue.Text, out int intResult))
                                newValue = new JValue(intResult);
                            else
                                throw new FormatException("请输入有效的整数");
                            break;
                        case JTokenType.Float:
                            if (double.TryParse(TxtNodeValue.Text, out double doubleResult))
                                newValue = new JValue(doubleResult);
                            else
                                throw new FormatException("请输入有效的数字");
                            break;
                        case JTokenType.Boolean:
                            if (bool.TryParse(TxtNodeValue.Text, out bool boolResult))
                                newValue = new JValue(boolResult);
                            else
                                throw new FormatException("请输入true或false");
                            break;
                        case JTokenType.Null:
                            newValue = JValue.CreateNull();
                            break;
                        default:
                            newValue = new JValue(TxtNodeValue.Text);
                            break;
                    }
                    
                    SelectedTreeNode.NodeValue = newValue;
                    
                                            // 更新节点标题以显示新的值
                        SelectedTreeNode.Header = CreateNodeHeader(SelectedTreeNode.NodeName, newValue, true);
                    
                    UpdateStatus("节点值已更新");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"更新值失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("请先选择一个有效的节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 右键菜单事件
        private void MenuItemAddNode_Click(object sender, RoutedEventArgs e)
        {
            AddNewNode(false);
        }

        private void MenuItemAddChildNode_Click(object sender, RoutedEventArgs e)
        {
            AddNewNode(true);
        }

        private void MenuItemEditNode_Click(object sender, RoutedEventArgs e)
        {
            EditSelectedNode();
        }

        private void MenuItemDeleteNode_Click(object sender, RoutedEventArgs e)
        {
            DeleteSelectedNode();
        }

        private void MenuItemExpandAll_Click(object sender, RoutedEventArgs e)
        {
            ExpandAllNodes(TreeViewJson.Items);
        }

        private void MenuItemCollapseAll_Click(object sender, RoutedEventArgs e)
        {
            CollapseAllNodes(TreeViewJson.Items);
        }

        private void MenuItemRefreshDisplay_Click(object sender, RoutedEventArgs e)
        {
            RefreshAllNodeHeaders();
            UpdateStatus("节点显示已刷新");
        }

        // 复制功能相关方法
        private void MenuItemCopyValue_Click(object sender, RoutedEventArgs e)
        {
            CopyNodeValue();
        }

        private void MenuItemCopyNodePath_Click(object sender, RoutedEventArgs e)
        {
            CopyNodePath();
        }

        private void MenuItemCopyGetFormat_Click(object sender, RoutedEventArgs e)
        {
            CopyGetFormat();
        }

        private void MenuItemCopyLFormat_Click(object sender, RoutedEventArgs e)
        {
            CopyLFormat();
        }

        private void MenuItemCopyLangFormat_Click(object sender, RoutedEventArgs e)
        {
            CopyLangFormat();
        }

        // 调用方法复制按钮事件
        private void BtnCopySetLanguage_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtSetLanguage.Text))
            {
                try
                {
                    Clipboard.SetText(TxtSetLanguage.Text);
                    UpdateStatus($"已复制设置语言代码: {TxtSetLanguage.Text}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnCopyGetMethod_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtGetMethod.Text))
            {
                try
                {
                    Clipboard.SetText(TxtGetMethod.Text);
                    UpdateStatus($"已复制 Get 方法代码: {TxtGetMethod.Text}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnCopyLMethod_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtLMethod.Text))
            {
                try
                {
                    Clipboard.SetText(TxtLMethod.Text);
                    UpdateStatus($"已复制 L() 方法代码: {TxtLMethod.Text}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnCopyLangMethod_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtLangMethod.Text))
            {
                try
                {
                    Clipboard.SetText(TxtLangMethod.Text);
                    UpdateStatus($"已复制 {{lang:}} 方法代码: {TxtLangMethod.Text}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // 帮助按钮点击事件
        private void BtnHelp_Click(object sender, RoutedEventArgs e)
        {
            ShowHelpDialog();
        }

        private void AddNewNode(bool asChild)
        {
            if (asChild && SelectedTreeNode == null)
            {
                MessageBox.Show("请先选择一个父节点来添加子节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var dialog = new AddNodeDialog();
            dialog.Owner = this; // 设置主窗体为所有者
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    // 检查是否有重复的节点名
                    if (asChild && SelectedTreeNode != null)
                    {
                        var existingChild = SelectedTreeNode.Items.Cast<TreeNodeItem>()
                            .FirstOrDefault(n => n.NodeName == dialog.NodeName);
                        
                        if (existingChild != null)
                        {
                            var result = MessageBox.Show(
                                $"节点 '{dialog.NodeName}' 已存在。是否要替换原有的节点值？\n\n" +
                                $"原值: {GetNodeValueString(existingChild.NodeValue)}\n" +
                                $"新值: {dialog.NodeValue}",
                                "节点已存在",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);
                            
                            if (result == MessageBoxResult.Yes)
                            {
                                // 替换现有节点
                                ReplaceExistingNode(existingChild, dialog.NodeName, dialog.NodeValue);
                                return;
                            }
                            else
                            {
                                return; // 用户选择不替换
                            }
                        }
                    }
                    else
                    {
                        // 检查根级别是否有重复节点名
                        var existingRoot = TreeViewJson.Items.Cast<TreeNodeItem>()
                            .FirstOrDefault(n => n.NodeName == dialog.NodeName);
                        
                        if (existingRoot != null)
                        {
                            var result = MessageBox.Show(
                                $"根节点 '{dialog.NodeName}' 已存在。是否要替换原有的节点值？\n\n" +
                                $"原值: {GetNodeValueString(existingRoot.NodeValue)}\n" +
                                $"新值: {dialog.NodeValue}",
                                "节点已存在",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);
                            
                            if (result == MessageBoxResult.Yes)
                            {
                                // 替换现有节点
                                ReplaceExistingNode(existingRoot, dialog.NodeName, dialog.NodeValue);
                                return;
                            }
                            else
                            {
                                return; // 用户选择不替换
                            }
                        }
                    }

                    // 检查父节点是否有值，如果有值则提醒用户
                    if (asChild && SelectedTreeNode != null && 
                        SelectedTreeNode.NodeValue is JValue jValue && 
                        jValue.Type != JTokenType.Null)
                    {
                        var result = MessageBox.Show(
                            $"父节点 '{SelectedTreeNode.NodeName}' 当前有值: {jValue}\n\n" +
                            $"添加子节点将会清空父节点的值。是否继续？",
                            "确认清空父节点值",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);
                        
                        if (result != MessageBoxResult.Yes)
                        {
                            return; // 用户选择不清空
                        }
                    }

                    // 创建新节点，根据输入内容智能判断类型
                    JToken nodeValue;
                    if (string.IsNullOrWhiteSpace(dialog.NodeValue))
                    {
                        nodeValue = new JObject(); // 空值创建为对象
                    }
                    else
                    {
                        // 尝试解析为JSON，如果失败则作为字符串处理
                        try
                        {
                            nodeValue = JToken.Parse(dialog.NodeValue);
                        }
                        catch
                        {
                            nodeValue = new JValue(dialog.NodeValue);
                        }
                    }

                    var newNode = new TreeNodeItem
                    {
                        Header = CreateNodeHeader(dialog.NodeName, nodeValue, false),
                        NodeName = dialog.NodeName,
                        NodeValue = nodeValue
                    };

                    if (asChild && SelectedTreeNode != null)
                    {
                        // 清空父节点的值
                        if (SelectedTreeNode.NodeValue is JValue)
                        {
                            SelectedTreeNode.NodeValue = new JObject();
                            SelectedTreeNode.Header = CreateNodeHeader(SelectedTreeNode.NodeName, SelectedTreeNode.NodeValue, true);
                        }
                        
                        // 确保父节点是展开的，以便显示新添加的子节点
                        if (SelectedTreeNode.Parent is TreeViewItem parentTreeViewItem)
                        {
                            parentTreeViewItem.IsExpanded = true;
                        }
                        SelectedTreeNode.IsExpanded = true;
                        SelectedTreeNode.Items.Add(newNode);
                        
                        // 刷新树形视图以确保新节点正确显示
                        TreeViewJson.Items.Refresh();
                        
                        UpdateStatus($"已添加子节点 '{dialog.NodeName}' 到父节点 '{SelectedTreeNode.NodeName}'");
                    }
                    else
                    {
                        TreeViewJson.Items.Add(newNode);
                        UpdateStatus($"已添加根节点: {dialog.NodeName}");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"添加节点失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void EditSelectedNode()
        {
            if (SelectedTreeNode != null)
            {
                var dialog = new EditNodeDialog(SelectedTreeNode.NodeName, GetNodeValueString(SelectedTreeNode.NodeValue));
                dialog.Owner = this; // 设置主窗体为所有者
                if (dialog.ShowDialog() == true)
                {
                    try
                    {
                        // 检查节点名称是否改变，如果改变则检查是否有重复
                        if (dialog.NodeName != SelectedTreeNode.NodeName)
                        {
                            TreeNodeItem parentNode = null;
                            if (SelectedTreeNode.Parent is TreeViewItem parentItem)
                            {
                                parentNode = parentItem as TreeNodeItem;
                            }

                            // 检查同级是否有重复节点名
                            var siblings = parentNode != null ? parentNode.Items.Cast<TreeNodeItem>() : TreeViewJson.Items.Cast<TreeNodeItem>();
                            var duplicateNode = siblings.FirstOrDefault(n => n != SelectedTreeNode && n.NodeName == dialog.NodeName);
                            
                            if (duplicateNode != null)
                            {
                                var result = MessageBox.Show(
                                    $"节点名称 '{dialog.NodeName}' 已存在。是否要替换原有的节点？\n\n" +
                                    $"原节点: {duplicateNode.NodeName} = {GetNodeValueString(duplicateNode.NodeValue)}\n" +
                                    $"新节点: {dialog.NodeName} = {dialog.NodeValue}",
                                    "节点名称冲突",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Question);
                                
                                if (result == MessageBoxResult.Yes)
                                {
                                    // 删除重复的节点
                                    if (parentNode != null)
                                    {
                                        parentNode.Items.Remove(duplicateNode);
                                    }
                                    else
                                    {
                                        TreeViewJson.Items.Remove(duplicateNode);
                                    }
                                }
                                else
                                {
                                    return; // 用户选择不替换
                                }
                            }
                        }

                        // 智能处理节点值
                        JToken newValue;
                        if (string.IsNullOrWhiteSpace(dialog.NodeValue))
                        {
                            newValue = new JObject(); // 空值创建为对象
                        }
                        else
                        {
                            // 尝试解析为JSON，如果失败则作为字符串处理
                            try
                            {
                                newValue = JToken.Parse(dialog.NodeValue);
                            }
                            catch
                            {
                                newValue = new JValue(dialog.NodeValue);
                            }
                        }

                        SelectedTreeNode.NodeName = dialog.NodeName;
                        SelectedTreeNode.NodeValue = newValue;
                        
                        // 更新节点标题以显示新的名称和值
                        SelectedTreeNode.Header = CreateNodeHeader(dialog.NodeName, newValue, true);
                        
                        // 刷新树形视图以确保更新正确显示
                        TreeViewJson.Items.Refresh();
                        
                        UpdateStatus($"节点已更新: {dialog.NodeName}");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"更新节点失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择一个要编辑的节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void DeleteSelectedNode()
        {
            if (SelectedTreeNode != null)
            {
                var result = MessageBox.Show($"确定要删除节点 '{SelectedTreeNode.NodeName}' 吗？", "确认删除", 
                    MessageBoxButton.YesNo, MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        string nodeName = SelectedTreeNode.NodeName;
                        
                        // 从树形视图中移除节点
                        if (SelectedTreeNode.Parent is TreeViewItem parentItem)
                        {
                            parentItem.Items.Remove(SelectedTreeNode);
                        }
                        else
                        {
                            TreeViewJson.Items.Remove(SelectedTreeNode);
                        }
                        
                        // 刷新树形视图以确保删除正确显示
                        TreeViewJson.Items.Refresh();
                        
                        UpdateStatus($"节点已删除: {nodeName}");
                        SelectedTreeNode = null;
                        ClearNodeProperties();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"删除节点失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            else
            {
                MessageBox.Show("请先选择一个要删除的节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void ClearNodeProperties()
        {
            TxtNodeName.Text = string.Empty;
            TxtNodeType.Text = string.Empty;
            TxtNodeValue.Text = string.Empty;
            
            // 清空调用方法TextBox
            TxtGetMethod.Text = string.Empty;
            TxtLMethod.Text = string.Empty;
            TxtLangMethod.Text = string.Empty;
        }

        private void ExpandAllNodes(ItemCollection items)
        {
            foreach (TreeViewItem item in items)
            {
                item.IsExpanded = true;
                if (item.Items.Count > 0)
                {
                    ExpandAllNodes(item.Items);
                }
            }
        }

        private void CollapseAllNodes(ItemCollection items)
        {
            foreach (TreeViewItem item in items)
            {
                item.IsExpanded = false;
                if (item.Items.Count > 0)
                {
                    CollapseAllNodes(item.Items);
                }
            }
        }

        private void SaveCurrentFile()
        {
            if (string.IsNullOrEmpty(CurrentFilePath))
            {
                MessageBox.Show("没有要保存的文件", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                // 从树形视图重建JSON数据
                var jsonData = RebuildJsonFromTree();
                
                // 验证JSON数据的有效性
                if (!ValidateJsonData(jsonData))
                {
                    MessageBox.Show("JSON数据无效，请检查节点结构", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
                
                string jsonString = JsonConvert.SerializeObject(jsonData, Formatting.Indented);
                File.WriteAllText(CurrentFilePath, jsonString, Encoding.UTF8);
                
                UpdateStatus("文件已保存");
                UpdateFileInfo(CurrentFilePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存文件失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool ValidateJsonData(JToken jsonData)
        {
            try
            {
                // 尝试序列化和反序列化来验证JSON的有效性
                string tempJson = JsonConvert.SerializeObject(jsonData);
                JToken.Parse(tempJson);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private JToken RebuildJsonFromTree()
        {
            if (TreeViewJson.Items.Count == 0) return new JObject();

            var root = new JObject();
            foreach (TreeNodeItem node in TreeViewJson.Items)
            {
                AddNodeToJson(root, node);
            }
            return root;
        }

        private void AddNodeToJson(JObject parent, TreeNodeItem node)
        {
            if (node.NodeValue is JValue)
            {
                parent[node.NodeName] = node.NodeValue;
            }
            else if (node.Items.Count > 0)
            {
                var childObject = new JObject();
                foreach (TreeNodeItem childNode in node.Items)
                {
                    AddNodeToJson(childObject, childNode);
                }
                parent[node.NodeName] = childObject;
            }
        }

        private T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T result)
                    return result;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        // 替换现有节点
        private void ReplaceExistingNode(TreeNodeItem existingNode, string newName, string newValue)
        {
            try
            {
                // 创建新的节点值
                JToken nodeValue;
                if (string.IsNullOrWhiteSpace(newValue))
                {
                    nodeValue = new JObject(); // 空值创建为对象
                }
                else
                {
                    // 尝试解析为JSON，如果失败则作为字符串处理
                    try
                    {
                        nodeValue = JToken.Parse(newValue);
                    }
                    catch
                    {
                        nodeValue = new JValue(newValue);
                    }
                }

                // 更新现有节点的名称和值
                existingNode.NodeName = newName;
                existingNode.NodeValue = nodeValue;
                existingNode.Header = CreateNodeHeader(newName, nodeValue, existingNode == SelectedTreeNode);

                // 刷新树形视图
                TreeViewJson.Items.Refresh();

                UpdateStatus($"已替换节点: {newName}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"替换节点失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // 复制节点值到剪贴板
        private void CopyNodeValue()
        {
            if (SelectedTreeNode != null && SelectedTreeNode.NodeValue is JValue jValue && jValue.Type != JTokenType.Null)
            {
                try
                {
                    string value = jValue.ToString();
                    Clipboard.SetText(value);
                    UpdateStatus($"已复制节点值: {value}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("只能复制有值的节点（对象和数组除外）", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 复制节点路径信息到剪贴板
        private void CopyNodePath()
        {
            if (SelectedTreeNode != null)
            {
                try
                {
                    string path = GetNodePath(SelectedTreeNode);
                    Clipboard.SetText(path);
                    UpdateStatus($"已复制节点路径: {path}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("请先选择一个节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 复制 Get 格式到剪贴板
        private void CopyGetFormat()
        {
            if (SelectedTreeNode != null)
            {
                try
                {
                    string path = GetNodePath(SelectedTreeNode);
                    string getFormat = $"Lang.Get(\"{path}\")";
                    Clipboard.SetText(getFormat);
                    UpdateStatus($"已复制 Get 格式: {getFormat}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("请先选择一个节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 复制 .L() 格式到剪贴板
        private void CopyLFormat()
        {
            if (SelectedTreeNode != null)
            {
                try
                {
                    string path = GetNodePath(SelectedTreeNode);
                    string lFormat = $"\"{path}\".L()";
                    Clipboard.SetText(lFormat);
                    UpdateStatus($"已复制 .L() 格式: {lFormat}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("请先选择一个节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 复制 {lang:} 格式到剪贴板
        private void CopyLangFormat()
        {
            if (SelectedTreeNode != null)
            {
                try
                {
                    string path = GetNodePath(SelectedTreeNode);
                    string langFormat = $"{{lang:Lang {path}}}";
                    Clipboard.SetText(langFormat);
                    UpdateStatus($"已复制 {{lang:}} 格式: {langFormat}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("请先选择一个节点", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // 获取节点的完整路径
        private string GetNodePath(TreeNodeItem node)
        {
            var pathParts = new List<string>();
            var currentNode = node;
            
            // 从当前节点向上遍历到根节点，收集路径信息
            while (currentNode != null)
            {
                pathParts.Insert(0, currentNode.NodeName);
                currentNode = currentNode.Parent as TreeNodeItem;
            }
            
            // 用点号连接路径部分
            return string.Join(".", pathParts);
        }

        // 更新调用方法TextBox的内容
        private void UpdateMethodTextBoxes(TreeNodeItem node)
        {
            // 检查节点是否有值（对象值除外）
            bool hasValue = node.NodeValue is JValue jValue && jValue.Type != JTokenType.Null;
            
            if (hasValue)
            {
                // 获取节点路径
                string nodePath = GetNodePath(node);
                
                // 填充各种调用方法格式
                TxtGetMethod.Text = $"Lang.Get(\"{nodePath}\")";
                TxtLMethod.Text = $"\"{nodePath}\".L()";
                TxtLangMethod.Text = $"{{lang:Lang {nodePath}}}";
            }
            else
            {
                // 如果节点没有值，清空调用方法TextBox
                TxtGetMethod.Text = string.Empty;
                TxtLMethod.Text = string.Empty;
                TxtLangMethod.Text = string.Empty;
            }
        }

        // 更新设置语言TextBox
        private void UpdateLanguageSetting()
        {
            string currentLanguageName = string.Empty;
            if (CmbFiles.SelectedItem != null)
            {
                currentLanguageName = CmbFiles.SelectedItem.ToString();
            }

            if (!string.IsNullOrEmpty(currentLanguageName))
            {
                TxtSetLanguage.Text = $"Lang.Set(\"{currentLanguageName}\")";
            }
            else
            {
                TxtSetLanguage.Text = string.Empty;
            }
        }

        // 显示帮助对话框
        private void ShowHelpDialog()
        {
            var helpDialog = new HelpDialog();
            helpDialog.Owner = this;
            helpDialog.ShowDialog();
        }
    }

    // 自定义树节点类
    public class TreeNodeItem : TreeViewItem
    {
        public string NodeName { get; set; }
        public JToken NodeValue { get; set; }
    }

    // 添加节点对话框
    public class AddNodeDialog : Window
    {
        public string NodeName { get; private set; }
        public string NodeValue { get; private set; }

        private TextBox TxtName;
        private TextBox TxtValue;

        public AddNodeDialog()
        {
            Title = "添加新节点";
            Width = 400;
            Height = 200;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 节点名称
            var lblName = new TextBlock { Text = "节点名称:", Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(lblName);
            
            TxtName = new TextBox { Margin = new Thickness(10) };
            Grid.SetColumn(TxtName, 1);
            grid.Children.Add(TxtName);

            // 节点值
            var lblValue = new TextBlock { Text = "节点值:", Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(lblValue, 1);
            grid.Children.Add(lblValue);
            
            TxtValue = new TextBox { Margin = new Thickness(10), ToolTip = "输入节点值。对于字符串直接输入文本，对于数字输入数字，对于布尔值输入true或false，留空则创建空对象" };
            Grid.SetRow(TxtValue, 1);
            Grid.SetColumn(TxtValue, 1);
            grid.Children.Add(TxtValue);

            // 按钮
            var buttonPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            Grid.SetRow(buttonPanel, 2);
            Grid.SetColumnSpan(buttonPanel, 2);
            var btnOk = new System.Windows.Controls.Button { Content = "确定", Width = 80, Margin = new Thickness(5) };
            var btnCancel = new System.Windows.Controls.Button { Content = "取消", Width = 80, Margin = new Thickness(5) };
            btnOk.Click += BtnOk_Click;
            btnCancel.Click += BtnCancel_Click;
            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);
            grid.Children.Add(buttonPanel);

            Content = grid;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                MessageBox.Show("请输入节点名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            NodeName = TxtName.Text;
            NodeValue = TxtValue.Text;
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // 编辑节点对话框
    public class EditNodeDialog : Window
    {
        public string NodeName { get; private set; }
        public string NodeValue { get; private set; }

        private TextBox TxtName;
        private TextBox TxtValue;

        public EditNodeDialog(string currentName, string currentValue)
        {
            Title = "编辑节点";
            Width = 400;
            Height = 200;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // 节点名称
            var lblName = new TextBlock { Text = "节点名称:", Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Add(lblName);
            
            TxtName = new TextBox { Text = currentName, Margin = new Thickness(10) };
            Grid.SetColumn(TxtName, 1);
            grid.Children.Add(TxtName);

            // 节点值
            var lblValue = new TextBlock { Text = "节点值:", Margin = new Thickness(10), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(lblValue, 1);
            grid.Children.Add(lblValue);
            
            TxtValue = new TextBox { Text = currentValue, Margin = new Thickness(10), ToolTip = "输入节点值。对于字符串直接输入文本，对于数字输入数字，对于布尔值输入true或false，留空则创建空对象" };
            Grid.SetRow(TxtValue, 1);
            Grid.SetColumn(TxtValue, 1);
            grid.Children.Add(TxtValue);

            // 按钮
            var buttonPanel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
            Grid.SetRow(buttonPanel, 2);
            Grid.SetColumnSpan(buttonPanel, 2);
            var btnOk = new System.Windows.Controls.Button { Content = "确定", Width = 80, Margin = new Thickness(5) };
            var btnCancel = new System.Windows.Controls.Button { Content = "取消", Width = 80, Margin = new Thickness(5) };
            btnOk.Click += BtnOk_Click;
            btnCancel.Click += BtnCancel_Click;
            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);
            grid.Children.Add(buttonPanel);

            Content = grid;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtName.Text))
            {
                MessageBox.Show("请输入节点名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            NodeName = TxtName.Text;
            NodeValue = TxtValue.Text;
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }

    // 帮助对话框
    public class HelpDialog : Window
    {
        public HelpDialog()
        {
            Title = "帮助信息 - JSON 语言包编辑器";
            Width = 600;
            Height = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 500;
            MinHeight = 400;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 标题
                         var titleBlock = new TextBlock
             {
                 Text = "JSON 语言包编辑器使用说明",
                 FontSize = 18,
                 FontWeight = FontWeights.Bold,
                 HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                 Margin = new Thickness(10)
             };
            Grid.SetRow(titleBlock, 0);
            grid.Children.Add(titleBlock);

            // 帮助内容
            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetRow(scrollViewer, 1);

            var helpText = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(20),
                LineHeight = 24,
                FontSize = 14
            };

            helpText.Text = GetHelpText();
            scrollViewer.Content = helpText;
            grid.Children.Add(scrollViewer);

            // 关闭按钮
                         var buttonPanel = new StackPanel
             {
                 Orientation = System.Windows.Controls.Orientation.Horizontal,
                 HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                 Margin = new Thickness(10)
             };
            Grid.SetRow(buttonPanel, 2);

            var btnClose = new Button
            {
                Content = "关闭",
                Width = 80,
                Height = 30,
                Margin = new Thickness(5)
            };
            btnClose.Click += (s, e) => Close();
            buttonPanel.Children.Add(btnClose);
            grid.Children.Add(buttonPanel);

            Content = grid;
        }

        private string GetHelpText()
        {
            return @"基本操作说明：

1. 文件管理
   • 语言目录：设置JSON语言包文件所在的目录
   • 选择文件：从下拉列表中选择要编辑的语言包文件
   • 保存：将修改后的内容保存到文件
   • 重新加载：重新加载当前文件

2. 节点操作
   • 添加节点：在根级别添加新节点
   • 添加子节点：为选中的节点添加子节点
   • 编辑节点：修改选中节点的名称和值
   • 删除节点：删除选中的节点

3. 右键菜单功能
   • 展开所有：展开所有节点
   • 折叠所有：折叠所有节点
   • 刷新显示：刷新节点显示

4. 复制功能
   • 复制值：复制节点的实际值
   • 复制节点信息：复制节点的完整路径
   • 复制 Get 格式：复制 Lang.Get(""路径"") 格式
   • 复制 L() 格式：复制 ""路径"".L() 格式
   • 复制 {lang:} 格式：复制 {lang:Lang 路径} 格式

5. 调用方法
   • 设置语言：显示当前语言包的设置代码
   • Get 方法：显示获取当前节点值的代码
   • L() 方法：显示使用 .L() 扩展方法的代码
   • XAML 方法：显示在XAML中使用的代码

6. 节点值类型
   • 字符串：直接输入文本内容
   • 数字：输入数字（整数或小数）
   • 布尔值：输入 true 或 false
   • 空值：留空或输入 null
   • 对象：留空创建空对象，可添加子节点

7. 注意事项
   • 添加子节点会清空父节点的值
   • 节点名称在同一级别必须唯一
   • 支持重复节点名检查，可选择替换
   • 自动保存文件信息（大小、修改时间等）


XLucas 淮南枭龙网络科技 https://0554h.com。";
        }
    }
}