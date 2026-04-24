# 游戏 XML 配表助手最终需求文档 V3  
## GameDataEditor / GameXmlEditor — Windows 桌面端策划工具

> 目标用途：本文件可直接提交给 Claude，用于生成完整项目骨架和核心代码。  
> 重要原则：本工具不是普通 XML 编辑器，而是 **游戏配置数据生产工具**，核心是 **模板驱动 + Excel 输入 + 任务队列 + 大 XML 流式处理 + 新增/修改双模式 + 单行 XML 片段导出**。

---

# 1. 项目定位

## 1.1 产品定义

开发一款 Windows 桌面工具，用于帮助游戏策划 / 数值策划 / 活动配置人员对大型 XML 配置表进行可视化处理、批量生成、批量修改和片段导出。

本工具最终定位为：

```txt
游戏数据生产工具
= 模板驱动
+ Excel驱动
+ 任务队列
+ 多XML表联动
+ 新增模式
+ 修改/Patch模式
+ 单行XML片段导出
```

不是传统意义上的完整 XML 编辑器。

---

## 1.2 典型使用场景

### 场景一：新增游戏物品

例如制作一个称号，需要同时生成：

```txt
goods.xml       物品基础表
outfit.xml      属性/外观表
outfitstar.xml  升星/成长表
```

这些表之间存在字段关联：

```txt
goods.ID → outfit.FashionID
goods.ID → outfit.NeedGoods
goods.ID → outfitstar.StarID
```

策划希望通过模板和 Excel，一次生成所有相关 XML 新增行。

---

### 场景二：新增不同类型物品

例如：

```txt
称号任务：goods + outfit + outfitstar
坐骑任务：goods + mount + mountstar
臂章任务：goods + armlet + armletstar
翅膀任务：goods + wing + wingstar
礼包任务：goods + reward + drop
```

每种任务使用不同模板。系统不能写死“称号”逻辑。

---

### 场景三：修改活动配置

例如活动表中：

```txt
第 1001~1005 行 = 红龙宝藏活动奖励
```

策划需要修改这些行的活动时间、奖励字段，或者在该活动奖励块中追加新奖励行。

系统需要支持：

```txt
首次通过行号定位
后续通过 Patch 标签定位
```

导出结果需要带标签，方便复制和再次定位：

```xml
<!-- BEGIN_PATCH 红龙宝藏_奖励 -->
<Activity ID="1001" StartTime="2026-05-01" EndTime="2026-05-07" Reward="5001,1">
<Activity ID="1002" StartTime="2026-05-01" EndTime="2026-05-07" Reward="5002,1">
<!-- END_PATCH 红龙宝藏_奖励 -->
```

---

## 1.3 核心目标

1. 支持拖入多个大型 XML 文件。
2. 自动识别 XML 表结构，并转换为表格预览。
3. 支持 10 万～20 万行级别 XML，不全量加载到 UI。
4. 支持可视化创建模板，同时模板可保存为 JSON。
5. 支持 Excel 作为主要输入源。
6. 支持 Excel 一行生成一个任务。
7. 支持任务队列顺序执行。
8. 支持一个任务同时对多张 XML 执行新增和修改操作。
9. 支持多表 ID 递增、字段关联、唯一校验。
10. 支持新增模式：生成新增行。
11. 支持修改模式：修改指定范围 / 标签范围内的数据。
12. 支持 Patch 标签定位。
13. 支持执行前预览生成结果。
14. 支持导出新增行 / 修改片段，格式必须与原 XML 一致。
15. 支持现代化 WPF UI。

---

# 2. 技术栈要求

## 2.1 技术选型

必须使用：

```txt
语言：C#
框架：.NET 8
UI：WPF
架构：MVVM
MVVM库：CommunityToolkit.Mvvm
Excel库：ClosedXML
XML扫描：System.Xml.XmlReader
JSON配置：System.Text.Json
```

---

## 2.2 禁止事项

以下内容必须禁止：

```txt
禁止使用 XDocument.Load 作为大文件主流程
禁止一次性把 10万～20万行 XML 全部加载进内存
禁止把 XML 全量绑定到 DataGrid
禁止写死 goods / outfit / outfitstar 业务逻辑
禁止写死字段名
禁止写死称号、坐骑、臂章等物品类型
禁止使用 XDocument.Save 导出新增片段
禁止导出多行格式化 XML
```

---

## 2.3 允许事项

可以在以下场景使用轻量 XML 工具：

```txt
1. 解析单行 XML 元素片段
2. 处理少量 PreviewRows
3. 单元测试
```

但核心大文件扫描必须使用 `XmlReader` 或按行流式读取。

---

# 3. XML 数据模型

## 3.1 已确认 XML 结构

用户的 XML 由导表工具生成，结构稳定：

```txt
一行 = 一个 XML 元素
数据全部在属性里
没有子节点
没有嵌套结构
节点名通常稳定
```

示例：

```xml
<Item ID="25001381" Categoriy="272" Title="DARK LORD" Title_zh="黑暗主宰" IconCode="5200168">
<DuiHuan ID="30001" FashionID="25001381" NeedGoods="25001381" Property="250,400|249,400" zhanLi="80000">
<OutFitStar ID="100001" StarID="25001381" StarLevel="1" StarParam="1.2" StarProperty="250,480">
```

注意：原始文件中的元素可能不是标准自闭合格式，而是：

```xml
<Item ...>
```

不是：

```xml
<Item ... />
```

导出时必须保持这种单行元素格式。

---

## 3.2 XML 表格化规则

系统加载 XML 后，需要将其转换为类似 Excel 的表格结构：

```txt
XML 元素名 = 行类型 / 节点名
XML 属性名 = 表格列名
XML 属性值 = 单元格值
每个 XML 元素 = 表格一行
```

示例：

```xml
<Item ID="1" Name="A" Quality="5">
<Item ID="2" Name="B" IconCode="1001">
```

转换为：

| ID | Name | Quality | IconCode |
|---|---|---|---|
| 1 | A | 5 | |
| 2 | B | | 1001 |

---

## 3.3 表头识别规则

表头生成规则：

```txt
1. 优先扫描前 100 行属性名形成 Headers。
2. 字段顺序以文件中首次出现顺序为准。
3. 后续发现的新字段追加到 Headers 末尾。
4. 如果某行缺少某字段，则显示为空。
5. 字段名大小写必须原样保留。
```

---

# 4. 大文件处理策略

## 4.1 文件规模

XML 文件可能达到：

```txt
10万～20万行
```

所以系统不能做全量 DOM 加载。

---

## 4.2 加载策略

拖入 XML 文件时，系统只做以下处理：

```txt
1. 读取前 50 行 → UI 预览 PreviewRows
2. 读取前 100 行 → 识别字段 Headers
3. 全文件流式扫描 → 统计 RowCount、MaxIds、UniqueIndexes
4. 不将全量 Rows 放入 UI
5. 本次生成的数据放入 AddedRows
6. Patch 修改结果放入 PatchPreviewRows / PatchFragments
```

---

## 4.3 XmlTable 模型必须这样设计

```csharp
public class XmlTable
{
    public string TableKey { get; set; } = string.Empty;       // 例如 goods / outfit / outfitstar / mount
    public string FilePath { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string RowNodeName { get; set; } = string.Empty;

    public List<string> Headers { get; set; } = new();

    // 只保存前50行预览，不保存全量
    public List<XmlRow> PreviewRows { get; set; } = new();

    // 只保存本次生成的新增行
    public List<XmlRow> AddedRows { get; set; } = new();

    // Patch修改后的片段
    public List<PatchFragment> PatchFragments { get; set; } = new();

    public int RowCount { get; set; }

    // 每个ID字段当前最大值
    public Dictionary<string, long> MaxIdsByField { get; set; } = new();

    // 唯一字段索引，用于防重复
    public Dictionary<string, HashSet<string>> UniqueIndexes { get; set; } = new();
}
```

---

## 4.4 XmlRow 模型

```csharp
public class XmlRow
{
    public string NodeName { get; set; } = string.Empty;

    public Dictionary<string, string> Fields { get; set; } = new();

    public bool IsNew { get; set; }

    public string SourceTableKey { get; set; } = string.Empty;

    public int? SourceLineNumber { get; set; }

    public string Get(string fieldName)
    {
        return Fields.TryGetValue(fieldName, out var value) ? value : string.Empty;
    }

    public void Set(string fieldName, string value)
    {
        Fields[fieldName] = value ?? string.Empty;
    }
}
```

---

## 4.5 大 XML 扫描服务

必须实现 `LargeXmlScannerService`。

### 功能

```txt
1. 流式扫描 XML。
2. 识别 RowNodeName。
3. 获取前 50 行 PreviewRows。
4. 获取前 100 行 Headers。
5. 扫描 ID 字段最大值。
6. 建立唯一字段 HashSet。
7. 统计总行数。
```

### 关键代码示例

```csharp
using System.Xml;

public class LargeXmlScannerService
{
    public XmlTable Scan(
        string filePath,
        string tableKey,
        int previewLimit = 50,
        int headerScanLimit = 100,
        List<string>? uniqueFields = null,
        List<string>? idFields = null)
    {
        var table = new XmlTable
        {
            TableKey = tableKey,
            FilePath = filePath,
            FileName = Path.GetFileName(filePath)
        };

        uniqueFields ??= new List<string> { "ID" };
        idFields ??= new List<string> { "ID" };

        foreach (var field in uniqueFields)
            table.UniqueIndexes[field] = new HashSet<string>();

        foreach (var field in idFields)
            table.MaxIdsByField[field] = 0;

        using var reader = XmlReader.Create(filePath, new XmlReaderSettings
        {
            IgnoreWhitespace = true,
            IgnoreComments = false
        });

        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
                continue;

            if (!reader.HasAttributes)
                continue;

            table.RowCount++;

            if (string.IsNullOrEmpty(table.RowNodeName))
                table.RowNodeName = reader.Name;

            var row = new XmlRow
            {
                NodeName = reader.Name,
                SourceTableKey = tableKey,
                SourceLineNumber = table.RowCount
            };

            while (reader.MoveToNextAttribute())
            {
                var name = reader.Name;
                var value = reader.Value;

                if (table.RowCount <= headerScanLimit && !table.Headers.Contains(name))
                    table.Headers.Add(name);

                if (table.RowCount <= previewLimit)
                    row.Fields[name] = value;

                if (uniqueFields.Contains(name))
                    table.UniqueIndexes[name].Add(value);

                if (idFields.Contains(name) && long.TryParse(value, out var id))
                    table.MaxIdsByField[name] = Math.Max(table.MaxIdsByField[name], id);
            }

            if (table.RowCount <= previewLimit)
                table.PreviewRows.Add(row);

            reader.MoveToElement();
        }

        return table;
    }
}
```

---

# 5. 表识别机制

## 5.1 表识别方式

表识别支持两种方式：

```txt
1. 文件名识别
2. 节点名识别
```

例如：

```txt
goods.xml       → goods
outfit.xml      → outfit
outfitstar.xml  → outfitstar
```

如果文件名不标准，则通过首个元素节点名识别：

```txt
Item       → goods
DuiHuan    → outfit
OutFitStar → outfitstar
```

---

## 5.2 表识别必须可配置

不能只写死三张表。需要支持用户后续通过模板或配置新增：

```txt
mount.xml
mountstar.xml
wing.xml
activity.xml
reward.xml
```

配置示例：

```json
{
  "tableDetectRules": [
    {
      "tableKey": "goods",
      "fileNameContains": "goods",
      "rowNodeName": "Item"
    },
    {
      "tableKey": "outfit",
      "fileNameContains": "outfit",
      "rowNodeName": "DuiHuan"
    },
    {
      "tableKey": "outfitstar",
      "fileNameContains": "outfitstar",
      "rowNodeName": "OutFitStar"
    }
  ]
}
```

---

# 6. 模板系统

## 6.1 模板定位

模板是系统核心。模板定义：

```txt
某类任务应该使用哪些 XML 表
每张表生成/修改哪些行
哪些字段默认值
哪些字段由 Excel 填入
哪些字段由规则计算
哪些字段互相关联
哪些字段需要唯一校验
哪些字段锁定
导出格式是什么
```

---

## 6.2 模板必须支持两种创建方式

```txt
1. UI 可视化创建模板
2. JSON 直接编辑模板
```

UI 中必须提供 JSON 预览 / 编辑区域，用户可直接修改 JSON 后重新加载。

---

## 6.3 模板设计器 Template Designer

第一版必须实现可视化创建模板，不能只依赖手写 JSON。

模板设计器需要包含：

### A. 基础信息

```txt
模板ID：title / mount / armlet
模板名称：称号模板 / 坐骑模板 / 臂章模板
模板描述
任务类型：新增 / 修改 / 混合
```

### B. 参与表选择

用户从已加载 XML 文件中选择该模板使用哪些表：

```txt
goods.xml
outfit.xml
outfitstar.xml
```

### C. 主表设置

```txt
主表：goods
主ID字段：ID
```

### D. 每张表生成规则

| 表 | 节点名 | 操作类型 | 生成行数 | ID字段 | 循环字段 |
|---|---|---|---:|---|---|
| goods | Item | Add | 1 | ID | |
| outfit | DuiHuan | Add | 1 | ID | |
| outfitstar | OutFitStar | Add | 5 | ID | StarLevel |

### E. 默认值设置

每个字段可设置默认值：

| 表 | 字段 | 默认值 | 是否锁定 | 是否必填 |
|---|---|---|---|---|
| goods | Categoriy | 272 | 是 | 是 |
| outfit | OutFitType | 4 | 是 | 是 |
| outfitstar | StarLevel | 自动循环 | 是 | 是 |

### F. 关系设置

可视化配置：

| 来源表 | 来源字段 | 关系类型 | 目标表 | 目标字段 |
|---|---|---|---|---|
| goods | ID | Copy | outfit | FashionID |
| goods | ID | Copy | outfit | NeedGoods |
| goods | ID | Copy | outfitstar | StarID |

关系类型至少支持：

```txt
Copy        复制
FixedValue  固定值
AutoId      自动ID
Formula     简单公式
Multiplier  倍率
Concat      字符串拼接
Excel       Excel字段映射
```

### G. Excel 字段映射

| Excel列 | 目标表 | 目标字段 | 必填 |
|---|---|---|---|
| titleZh | goods | Title_zh | 是 |
| titleEn | goods | Title | 是 |
| property | outfit | Property | 是 |
| zhanLi | outfit | zhanLi | 是 |

### H. Patch 设置

用于修改模式：

```txt
Patch活动名称输入字段
Patch模块名称输入字段
是否自动生成 BEGIN / END 标签
首次定位方式：行号
后续定位方式：标签优先
```

---

## 6.4 TaskTemplate 模型

```csharp
public class TaskTemplate
{
    public string TemplateId { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    // Add / Modify / Mixed
    public string Mode { get; set; } = "Add";

    public List<string> RequiredTables { get; set; } = new();

    public string MainTable { get; set; } = string.Empty;
    public string MainIdField { get; set; } = "ID";

    public List<TableOperationRule> Operations { get; set; } = new();

    public Dictionary<string, Dictionary<string, string>> DefaultValues { get; set; } = new();

    public Dictionary<string, List<string>> LockedFields { get; set; } = new();

    public Dictionary<string, List<string>> RequiredFields { get; set; } = new();

    public List<IdRule> IdRules { get; set; } = new();

    public List<RelationRule> Relations { get; set; } = new();

    public List<ExcelMapping> ExcelMappings { get; set; } = new();

    public List<FormulaRule> FormulaRules { get; set; } = new();

    public PatchTemplateOptions? PatchOptions { get; set; }
}
```

---

## 6.5 TableOperationRule

一个任务可能同时新增和修改多张 XML，所以模板不能只有“新增模式”或“修改模式”，而应由多个操作步骤组成。

```csharp
public class TableOperationRule
{
    public string OperationId { get; set; } = string.Empty;

    // Add / Modify / AppendInPatch
    public string OperationType { get; set; } = "Add";

    public string TableKey { get; set; } = string.Empty;

    public string RowNodeName { get; set; } = string.Empty;

    public int RowCount { get; set; } = 1;

    public string? LoopField { get; set; }
    public int? LoopStart { get; set; }
    public int? LoopEnd { get; set; }

    public string IdField { get; set; } = "ID";

    // Modify/Patch 使用
    public string? PatchNameInputKey { get; set; }
    public string? PatchModuleInputKey { get; set; }
    public string? StartLineInputKey { get; set; }
    public string? EndLineInputKey { get; set; }
}
```

---

# 7. Excel 系统

## 7.1 Excel 的角色

Excel 是系统的主要数据输入源。

```txt
Excel 一行 = 一个任务
Excel 列名 = 输入字段
模板中的 ExcelMappings 决定 Excel 列写入哪个 XML 字段
```

---

## 7.2 Excel 支持两种导入模式

### 模式 A：单模板模式

用户导入 Excel 前先选择模板：

```txt
当前 Excel 全部按“称号模板”导入
```

Excel 中每一行都生成一个称号任务。

适合：

```txt
整张表都是称号
整张表都是坐骑
整张表都是臂章
```

---

### 模式 B：混合模板模式

Excel 中有一列指定模板，例如：

```txt
template
模板
类型
taskType
```

示例：

| template | taskName | titleZh | titleEn | property | zhanLi |
|---|---|---|---|---|---|
| title | 黑暗主宰 | 黑暗主宰 | DARK LORD | 250,400 | 80000 |
| mount | 赤焰战马 | 赤焰战马 | FLAME HORSE | 250,600 | 120000 |
| armlet | 荣耀臂章 | 荣耀臂章 | GLORY ARMLET | 250,300 | 60000 |

系统按 template 列匹配模板。

---

## 7.3 Excel 结构

用户已确认 Excel 结构相对固定，因此第一版不需要复杂智能匹配，但必须支持：

```txt
固定列名映射
Excel列 → 模板输入字段
模板输入字段 → XML目标字段
```

---

## 7.4 ExcelMapping 模型

```csharp
public class ExcelMapping
{
    public string ExcelColumn { get; set; } = string.Empty;
    public string InputKey { get; set; } = string.Empty;

    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;

    public bool Required { get; set; }
    public string DefaultValue { get; set; } = string.Empty;
}
```

---

## 7.5 ExcelImportService

必须使用 ClosedXML。

```csharp
public class ExcelImportService
{
    public List<GenerationTask> ImportAsTasks(
        string excelPath,
        List<TaskTemplate> templates,
        string? selectedTemplateId = null,
        string templateColumnName = "template")
    {
        // 1. 打开Excel
        // 2. 读取第一行为列名
        // 3. 每一行转成 GenerationTask
        // 4. 单模板模式使用 selectedTemplateId
        // 5. 混合模板模式从 templateColumnName 获取模板ID
        throw new NotImplementedException();
    }
}
```

---

# 8. 任务队列系统

## 8.1 任务定义

任务表示“一次要生成或修改的内容”。

一个任务可以包含多个操作：

```txt
新增 goods
新增 outfit
新增 outfitstar
修改 activity
追加 reward
```

所以任务不是简单 Add 或 Modify，而是由模板中的 `Operations` 决定。

---

## 8.2 GenerationTask 模型

```csharp
public class GenerationTask
{
    public string TaskId { get; set; } = Guid.NewGuid().ToString();

    public string TaskName { get; set; } = string.Empty;

    public string TemplateId { get; set; } = string.Empty;

    public int Order { get; set; }

    public Dictionary<string, string> InputValues { get; set; } = new();

    public TaskStatus Status { get; set; } = TaskStatus.Pending;

    public List<string> Logs { get; set; } = new();

    public List<XmlRow> PreviewAddedRows { get; set; } = new();

    public List<PatchFragment> PreviewPatchFragments { get; set; } = new();
}
```

---

## 8.3 TaskStatus

```csharp
public enum TaskStatus
{
    Pending,
    Previewed,
    Running,
    Success,
    Failed,
    Skipped
}
```

---

## 8.4 执行规则

任务队列执行规则：

```txt
1. 按 Order 从小到大执行。
2. 任意任务失败，立即停止。
3. 后续任务不执行。
4. 不自动回滚。
5. 失败任务显示错误信息。
6. 用户修复后可重新执行。
```

---

## 8.5 预览机制

执行前必须支持预览。

流程：

```txt
导入Excel / 手动添加任务
↓
生成任务列表
↓
点击“预览生成结果”
↓
系统只在内存中生成 PreviewAddedRows / PreviewPatchFragments
↓
用户确认无误
↓
点击“执行/导出”
```

---

# 9. 新增模式 Add Mode

## 9.1 用途

用于新增：

```txt
称号
坐骑
臂章
翅膀
道具
礼包
其他配置
```

---

## 9.2 行生成规则

模板决定每张表生成几行。

示例：

```txt
goods       生成 1 行
outfit      生成 1 行
outfitstar  生成 5 行，StarLevel 1~5
```

---

## 9.3 生成流程

```txt
1. 根据模板创建空 XmlRow。
2. 应用默认值。
3. 应用 ID 规则。
4. 应用 Excel 输入。
5. 应用循环字段。
6. 应用表关系。
7. 应用公式。
8. 加入对应 XmlTable.AddedRows。
```

---

# 10. 修改模式 Patch / Modify Mode

## 10.1 用途

用于修改已有 XML 中的指定模块，例如：

```txt
活动时间
活动奖励
兑换奖励
礼包内容
指定范围内的字段值
```

---

## 10.2 用户输入

Patch 任务需要用户输入：

```txt
活动名称：例如 红龙宝藏
模块名称：例如 奖励 / awards / 第2组奖励
首次起始行：例如 1001
首次结束行：例如 1005
要修改的字段值
是否在 Patch 范围内追加新行
```

界面上建议提供两个标签输入框：

```txt
活动名称
模块名称
```

系统根据这两个字段生成 Patch 标签。

---

## 10.3 Patch 标签格式

用户希望使用中文名称。

格式：

```xml
<!-- BEGIN_PATCH 红龙宝藏_奖励 -->
...
<!-- END_PATCH 红龙宝藏_奖励 -->
```

标签名由：

```txt
活动名称 + "_" + 模块名称
```

生成。

---

## 10.4 定位规则

修改模式定位优先级：

```txt
1. 优先查找 BEGIN_PATCH / END_PATCH 标签。
2. 如果找不到标签，则使用用户输入的起始行 / 结束行。
3. 首次 Patch 通常使用行号定位，并导出带标签片段。
4. 后续 Patch 使用标签定位。
```

---

## 10.5 支持操作

V1 支持：

```txt
修改已有行字段值
在 Patch 标签范围内追加新行
导出修改后的 Patch 片段
```

V1 不做：

```txt
删除行
修改已有节点名
复杂结构调整
```

V2 再支持：

```txt
新增节点名
表结构升级
删除行
复杂插入规则
```

---

## 10.6 PatchFragment 模型

```csharp
public class PatchFragment
{
    public string TableKey { get; set; } = string.Empty;

    public string PatchName { get; set; } = string.Empty;

    public string BeginMarker => $"<!-- BEGIN_PATCH {PatchName} -->";
    public string EndMarker => $"<!-- END_PATCH {PatchName} -->";

    public List<XmlRow> Rows { get; set; } = new();

    public int? SourceStartLine { get; set; }
    public int? SourceEndLine { get; set; }
}
```

---

## 10.7 PatchService 关键能力

```txt
1. 按标签读取 Patch 范围。
2. 按行号读取指定范围。
3. 解析范围内单行 XML。
4. 修改字段。
5. 追加新行。
6. 导出带 BEGIN / END 标签的片段。
```

---

# 11. ID 系统

## 11.1 已确认规则

ID 不是简单全表统一递增。

不同表有自己的 ID 区间，例如：

```txt
goods.ID 可能是 25000000 段
outfit.ID 可能是 30000 段
outfitstar.ID 可能是 100000 段
```

但表之间也存在关联字段：

```txt
goods.ID → outfit.FashionID
goods.ID → outfit.NeedGoods
goods.ID → outfitstar.StarID
```

所以系统需要区分：

```txt
ID生成规则
字段关联规则
```

---

## 11.2 IdRule 模型

```csharp
public class IdRule
{
    public string TableKey { get; set; } = string.Empty;

    public string FieldName { get; set; } = "ID";

    // AutoIncrement / CopyFrom / Fixed / Excel
    public string Mode { get; set; } = "AutoIncrement";

    public long Step { get; set; } = 1;

    public string? SourceTable { get; set; }

    public string? SourceField { get; set; }

    public string? ExcelColumn { get; set; }
}
```

---

## 11.3 自动递增规则

对于 AutoIncrement：

```txt
当前新ID = XmlTable.MaxIdsByField[字段] + Step
生成后必须更新 MaxIdsByField
生成后必须加入 UniqueIndexes
```

---

## 11.4 唯一校验

模板可配置哪些字段必须唯一。

示例：

```json
{
  "uniqueFields": {
    "goods": ["ID"],
    "outfit": ["ID", "FashionID"],
    "outfitstar": ["ID"]
  }
}
```

生成时必须检查：

```txt
1. 原 XML 中是否已存在
2. 本次 AddedRows 中是否已存在
3. 同一任务队列中是否重复
```

---

# 12. 关系与规则引擎

## 12.1 RelationRule

```csharp
public class RelationRule
{
    public string SourceTable { get; set; } = string.Empty;
    public string SourceField { get; set; } = string.Empty;

    public string TargetTable { get; set; } = string.Empty;
    public string TargetField { get; set; } = string.Empty;

    // Copy / FixedValue / Formula / Multiplier / Concat / Excel
    public string RuleType { get; set; } = "Copy";

    public string? FixedValue { get; set; }

    public string? Expression { get; set; }
}
```

---

## 12.2 第一版规则类型

V1 至少实现：

```txt
Copy
FixedValue
AutoId
Excel
SimpleFormula
```

高级复杂公式可放 V2。

---

## 12.3 规则执行顺序

必须按以下顺序执行：

```txt
1. 创建行
2. 默认值
3. ID生成
4. Excel输入
5. 循环字段
6. 关联关系
7. 公式
8. 校验
```

---

# 13. Property 字段处理

## 13.1 格式

常见字段：

```txt
Property
RandomProperty
StarProperty
```

格式：

```txt
250,400|249,400|259,0.1
```

含义：

| 属性ID | 值 |
|---|---|
| 250 | 400 |
| 249 | 400 |
| 259 | 0.1 |

---

## 13.2 功能要求

必须支持：

```txt
解析成表格
编辑属性ID和值
校验格式
重新组装回字符串
禁止中文逗号
禁止多余分隔符
```

---

## 13.3 PropertyParserService

```csharp
public class PropertyParserService
{
    public List<PropertyEntry> Parse(string raw) { /* 实现 */ }

    public string Build(List<PropertyEntry> entries) { /* 实现 */ }

    public bool IsValid(string raw, out string error) { /* 实现 */ }
}
```

---

# 14. XML 单行导出系统

## 14.1 核心要求

用户导出结果是为了复制粘贴到原 XML 文件中，因此必须保持原格式：

```xml
<Item ID="25001381" Categoriy="272" Title="DARK LORD" Title_zh="黑暗主宰">
```

禁止导出成：

```xml
<Item
  ID="25001381"
  Categoriy="272"
/>
```

---

## 14.2 导出模式

必须支持：

```txt
1. 导出本次新增行
2. 导出 Patch 修改片段
3. 导出完整新文件（可选）
```

默认：

```txt
导出本次新增行 + Patch片段
```

---

## 14.3 输出文件建议

执行任务队列后按表输出：

```txt
/export/
  goods_added.xml
  outfit_added.xml
  outfitstar_added.xml
  activity_patch.xml
```

---

## 14.4 XmlLineWriterService

必须实现自定义单行 XML 写入器。

```csharp
using System.Security;
using System.Text;

public class XmlLineWriterService
{
    public string BuildElementLine(XmlRow row, List<string> headers, bool selfClosing = false)
    {
        var attributes = new List<string>();

        foreach (var header in headers)
        {
            if (!row.Fields.TryGetValue(header, out var value))
                continue;

            var escaped = SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;
            attributes.Add($"{header}=\"{escaped}\"");
        }

        var attrText = string.Join(" ", attributes);

        if (selfClosing)
            return $"<{row.NodeName} {attrText} />";

        return $"<{row.NodeName} {attrText}>";
    }

    public void ExportAddedRows(XmlTable table, string outputPath)
    {
        var lines = table.AddedRows
            .Select(row => BuildElementLine(row, table.Headers, selfClosing: false))
            .ToList();

        File.WriteAllLines(outputPath, lines, Encoding.UTF8);
    }

    public void ExportPatchFragment(PatchFragment fragment, List<string> headers, string outputPath)
    {
        var lines = new List<string>
        {
            fragment.BeginMarker
        };

        lines.AddRange(fragment.Rows.Select(row => BuildElementLine(row, headers, selfClosing: false)));

        lines.Add(fragment.EndMarker);

        File.WriteAllLines(outputPath, lines, Encoding.UTF8);
    }
}
```

---

# 15. UI 设计要求

## 15.1 UI 风格

用户要求 UI 现代化，不是粗糙 Demo。

建议：

```txt
深浅色主题可选
清晰分区
扁平化按钮
卡片式面板
现代化 DataGrid
状态标签
错误提示明显
```

---

## 15.2 总体布局采用方案 B

用户选择方案 B：偏数据工具。

```txt
顶部：工具栏
中上：任务列表
中下：XML预览 / 新增数据 / Patch片段 / 日志
右侧：属性编辑 / 模板设置 / JSON预览
```

---

## 15.3 主界面结构

```txt
┌────────────────────────────────────────────────────────┐
│ 顶部工具栏：导入XML / 导入Excel / 模板设计器 / 预览 / 执行 / 导出 │
├──────────────────────────────────────────────┬─────────┤
│ 任务列表 DataGrid                             │ 右侧面板 │
│ 顺序 | 模板 | 名称 | 状态 | 错误              │ 属性编辑 │
├──────────────────────────────────────────────┤ 模板设置 │
│ TabControl                                    │ JSON预览 │
│ - XML预览                                    │          │
│ - 新增数据                                   │          │
│ - Patch片段                                  │          │
│ - 执行日志                                   │          │
└──────────────────────────────────────────────┴─────────┘
```

---

## 15.4 主要页面

必须包含：

```txt
1. 主工作台 WorkbenchView
2. XML文件面板 XmlFilesView
3. 任务队列 TaskQueueView
4. 模板设计器 TemplateDesignerView
5. Excel导入映射 ExcelImportView
6. 数据预览 DataPreviewView
7. 新增行预览 AddedRowsView
8. Patch片段预览 PatchPreviewView
9. 日志与错误 ValidationLogView
10. 右侧属性编辑 InspectorPanelView
```

---

# 16. 项目结构

Claude 需要按以下结构创建项目。

```txt
GameDataEditor/
│
├─ GameDataEditor.App/
│  ├─ App.xaml
│  ├─ MainWindow.xaml
│  ├─ MainWindow.xaml.cs
│  │
│  ├─ Views/
│  │  ├─ WorkbenchView.xaml
│  │  ├─ XmlFilesView.xaml
│  │  ├─ TaskQueueView.xaml
│  │  ├─ TemplateDesignerView.xaml
│  │  ├─ ExcelImportView.xaml
│  │  ├─ DataPreviewView.xaml
│  │  ├─ AddedRowsView.xaml
│  │  ├─ PatchPreviewView.xaml
│  │  ├─ InspectorPanelView.xaml
│  │  └─ ValidationLogView.xaml
│  │
│  ├─ ViewModels/
│  │  ├─ MainViewModel.cs
│  │  ├─ WorkbenchViewModel.cs
│  │  ├─ XmlFileViewModel.cs
│  │  ├─ TaskQueueViewModel.cs
│  │  ├─ GenerationTaskViewModel.cs
│  │  ├─ TemplateDesignerViewModel.cs
│  │  ├─ ExcelImportViewModel.cs
│  │  ├─ DataPreviewViewModel.cs
│  │  ├─ InspectorPanelViewModel.cs
│  │  └─ ValidationLogViewModel.cs
│
├─ GameDataEditor.Core/
│  ├─ Models/
│  │  ├─ XmlTable.cs
│  │  ├─ XmlRow.cs
│  │  ├─ PropertyEntry.cs
│  │  ├─ TaskTemplate.cs
│  │  ├─ TableOperationRule.cs
│  │  ├─ GenerationTask.cs
│  │  ├─ IdRule.cs
│  │  ├─ RelationRule.cs
│  │  ├─ FormulaRule.cs
│  │  ├─ ExcelMapping.cs
│  │  ├─ PatchFragment.cs
│  │  ├─ PatchTemplateOptions.cs
│  │  └─ ValidationMessage.cs
│  │
│  ├─ Services/
│  │  ├─ LargeXmlScannerService.cs
│  │  ├─ TableDetectService.cs
│  │  ├─ SingleLineXmlParser.cs
│  │  ├─ XmlLineWriterService.cs
│  │  ├─ TemplateService.cs
│  │  ├─ TemplateJsonService.cs
│  │  ├─ ExcelImportService.cs
│  │  ├─ TaskQueueExecutor.cs
│  │  ├─ RuleEngine.cs
│  │  ├─ IdGenerateService.cs
│  │  ├─ RelationService.cs
│  │  ├─ PatchService.cs
│  │  ├─ PropertyParserService.cs
│  │  └─ ValidationService.cs
│  │
│  ├─ Enums/
│  │  ├─ TaskStatus.cs
│  │  ├─ OperationType.cs
│  │  ├─ RuleType.cs
│  │  └─ TemplateMode.cs
│
├─ GameDataEditor.Config/
│  ├─ templates/
│  │  ├─ title_template.json
│  │  ├─ mount_template.json
│  │  └─ activity_patch_template.json
│  │
│  ├─ table_detect_rules.json
│  └─ appsettings.json
│
└─ GameDataEditor.Tests/
   ├─ LargeXmlScannerTests.cs
   ├─ ExcelImportTests.cs
   ├─ TemplateTests.cs
   ├─ TaskQueueTests.cs
   ├─ PatchServiceTests.cs
   ├─ XmlLineWriterTests.cs
   └─ PropertyParserTests.cs
```

---

# 17. 示例模板：称号模板

```json
{
  "templateId": "title",
  "templateName": "称号模板",
  "description": "生成称号相关 goods/outfit/outfitstar 数据",
  "mode": "Add",
  "requiredTables": ["goods", "outfit", "outfitstar"],
  "mainTable": "goods",
  "mainIdField": "ID",

  "operations": [
    {
      "operationId": "add_goods",
      "operationType": "Add",
      "tableKey": "goods",
      "rowNodeName": "Item",
      "rowCount": 1,
      "idField": "ID"
    },
    {
      "operationId": "add_outfit",
      "operationType": "Add",
      "tableKey": "outfit",
      "rowNodeName": "DuiHuan",
      "rowCount": 1,
      "idField": "ID"
    },
    {
      "operationId": "add_outfitstar",
      "operationType": "Add",
      "tableKey": "outfitstar",
      "rowNodeName": "OutFitStar",
      "rowCount": 5,
      "idField": "ID",
      "loopField": "StarLevel",
      "loopStart": 1,
      "loopEnd": 5
    }
  ],

  "defaultValues": {
    "goods": {
      "Categoriy": "272",
      "BeiBaoType": "2",
      "PickUp": "3",
      "GoodsQuality": "5",
      "SaleStatus": "1",
      "GoodsColor": "ff77ac",
      "FallGoodsColor": "ff77ac"
    },
    "outfit": {
      "OutFitType": "4",
      "Type": "7",
      "UIScale": "0.67",
      "ShowTime": "-1"
    },
    "outfitstar": {
      "StarCost": "",
      "MoneyCost": "",
      "ZhanLiUp": "0"
    }
  },

  "lockedFields": {
    "goods": ["Categoriy", "BeiBaoType", "PickUp", "GoodsQuality"],
    "outfit": ["OutFitType", "Type", "ShowTime"],
    "outfitstar": ["StarLevel"]
  },

  "requiredFields": {
    "goods": ["ID", "Title", "Title_zh"],
    "outfit": ["ID", "FashionID", "NeedGoods", "Property"],
    "outfitstar": ["ID", "StarID", "StarLevel"]
  },

  "idRules": [
    {
      "tableKey": "goods",
      "fieldName": "ID",
      "mode": "AutoIncrement",
      "step": 1
    },
    {
      "tableKey": "outfit",
      "fieldName": "ID",
      "mode": "AutoIncrement",
      "step": 1
    },
    {
      "tableKey": "outfitstar",
      "fieldName": "ID",
      "mode": "AutoIncrement",
      "step": 1
    }
  ],

  "relations": [
    {
      "sourceTable": "goods",
      "sourceField": "ID",
      "targetTable": "outfit",
      "targetField": "FashionID",
      "ruleType": "Copy"
    },
    {
      "sourceTable": "goods",
      "sourceField": "ID",
      "targetTable": "outfit",
      "targetField": "NeedGoods",
      "ruleType": "Copy"
    },
    {
      "sourceTable": "goods",
      "sourceField": "ID",
      "targetTable": "outfitstar",
      "targetField": "StarID",
      "ruleType": "Copy"
    }
  ],

  "excelMappings": [
    {
      "excelColumn": "titleZh",
      "inputKey": "titleZh",
      "targetTable": "goods",
      "targetField": "Title_zh",
      "required": true
    },
    {
      "excelColumn": "titleEn",
      "inputKey": "titleEn",
      "targetTable": "goods",
      "targetField": "Title",
      "required": true
    },
    {
      "excelColumn": "property",
      "inputKey": "property",
      "targetTable": "outfit",
      "targetField": "Property",
      "required": true
    },
    {
      "excelColumn": "zhanLi",
      "inputKey": "zhanLi",
      "targetTable": "outfit",
      "targetField": "zhanLi",
      "required": true
    },
    {
      "excelColumn": "iconCode",
      "inputKey": "iconCode",
      "targetTable": "goods",
      "targetField": "IconCode",
      "required": false
    }
  ]
}
```

---

# 18. 示例模板：活动 Patch 模板

```json
{
  "templateId": "activity_reward_patch",
  "templateName": "活动奖励修改模板",
  "description": "修改指定活动奖励区域，并导出带标签的Patch片段",
  "mode": "Modify",
  "requiredTables": ["activity"],
  "mainTable": "activity",
  "mainIdField": "ID",

  "operations": [
    {
      "operationId": "patch_activity_reward",
      "operationType": "Modify",
      "tableKey": "activity",
      "rowNodeName": "Activity",
      "rowCount": 0,
      "idField": "ID",
      "patchNameInputKey": "activityName",
      "patchModuleInputKey": "moduleName",
      "startLineInputKey": "startLine",
      "endLineInputKey": "endLine"
    }
  ],

  "excelMappings": [
    {
      "excelColumn": "activityName",
      "inputKey": "activityName",
      "targetTable": "activity",
      "targetField": "",
      "required": true
    },
    {
      "excelColumn": "moduleName",
      "inputKey": "moduleName",
      "targetTable": "activity",
      "targetField": "",
      "required": true
    },
    {
      "excelColumn": "startLine",
      "inputKey": "startLine",
      "targetTable": "activity",
      "targetField": "",
      "required": false
    },
    {
      "excelColumn": "endLine",
      "inputKey": "endLine",
      "targetTable": "activity",
      "targetField": "",
      "required": false
    },
    {
      "excelColumn": "startTime",
      "inputKey": "startTime",
      "targetTable": "activity",
      "targetField": "StartTime",
      "required": false
    },
    {
      "excelColumn": "endTime",
      "inputKey": "endTime",
      "targetTable": "activity",
      "targetField": "EndTime",
      "required": false
    },
    {
      "excelColumn": "reward",
      "inputKey": "reward",
      "targetTable": "activity",
      "targetField": "Reward",
      "required": false
    }
  ],

  "patchOptions": {
    "markerFormat": "ChineseName",
    "useMarkerFirst": true,
    "fallbackToLineRange": true,
    "allowAppendRows": true,
    "allowDeleteRows": false,
    "allowRenameNode": false
  }
}
```

---

# 19. 验证与校验

## 19.1 必须校验

```txt
1. XML文件是否已加载
2. 模板所需表是否全部存在
3. Excel必填列是否存在
4. 每个任务必填输入是否存在
5. ID是否重复
6. 外键关联是否能找到来源
7. Property格式是否合法
8. Patch标签是否成对存在
9. Patch找不到标签时是否有有效行号
10. 任务执行失败时停止队列
```

---

## 19.2 ValidationMessage 模型

```csharp
public class ValidationMessage
{
    public string Level { get; set; } = "Error"; // Info / Warning / Error
    public string Message { get; set; } = string.Empty;
    public string? TableKey { get; set; }
    public string? TaskId { get; set; }
    public string? FieldName { get; set; }
}
```

---

# 20. Claude 必须优先实现的 MVP 范围

## 20.1 第一阶段必须完成

```txt
1. WPF + .NET 8 + MVVM 项目结构
2. 主界面现代化布局
3. 拖拽导入 XML
4. XmlReader 流式扫描 XML
5. 显示 XML 文件列表
6. 显示 PreviewRows
7. 建立 Headers / MaxIds / UniqueIndexes
8. 模板 JSON 加载
9. 简单模板设计器 UI
10. Excel 导入为任务列表
11. 任务列表展示
12. 任务预览
13. 新增模式 Add
14. 单行 XML 新增行导出
15. 基础校验
```

---

## 20.2 第二阶段实现

```txt
1. Patch 修改模式
2. Patch 标签定位
3. Patch 行号兜底
4. Patch 片段导出
5. Excel混合模板模式
6. Property可视化编辑器
7. 规则引擎增强
```

---

## 20.3 V2 后续

```txt
1. 删除行
2. 修改节点名
3. 新增节点类型
4. 表结构升级
5. 复杂公式系统
6. 模板继承
7. Git Diff
8. 完整覆盖原XML导出
```

---

# 21. Claude 最终执行指令

以下内容是给 Claude 的最终开发指令：

```txt
请根据本需求文档，使用 C# + WPF + .NET 8 开发一个 Windows 桌面应用，项目名为 GameDataEditor。

你必须遵守以下要求：

1. 使用 MVVM 架构。
2. 使用 CommunityToolkit.Mvvm。
3. 使用 ClosedXML 读取 Excel。
4. 使用 XmlReader 流式扫描大型 XML。
5. 禁止使用 XDocument.Load 作为大文件主流程。
6. 禁止全量加载 XML 到 UI。
7. XML 表格必须动态列，不能写死字段。
8. 模板必须驱动所有生成逻辑，不能写死称号/坐骑逻辑。
9. 模板必须支持 JSON 保存/加载。
10. 第一版需要有 Template Designer UI，可以可视化配置模板基础信息、参与表、字段映射、默认值、关系规则。
11. Excel 导入支持单模板模式和混合模板模式。
12. 任务队列支持顺序执行，失败即停止。
13. 执行前必须支持预览。
14. 新增模式必须把生成行写入 XmlTable.AddedRows。
15. 导出必须使用自定义 XmlLineWriterService，输出单行 XML 元素。
16. 默认只导出本次新增行和 Patch 片段，方便复制粘贴。
17. 修改模式 Patch 必须支持中文 BEGIN_PATCH / END_PATCH 标签。
18. Patch 定位优先使用标签，找不到标签再使用行号范围。
19. 一个任务可以包含多个操作，且可以同时对多张 XML 执行新增和修改。
20. UI 使用偏数据工具布局：上方任务列表，下方数据预览/新增数据/Patch片段/日志，右侧属性编辑和模板设置。

请生成完整可运行的项目骨架和核心代码，至少包括：

- 项目结构
- Models
- Services
- ViewModels
- MainWindow.xaml
- LargeXmlScannerService
- XmlLineWriterService
- TemplateJsonService
- ExcelImportService
- TaskQueueExecutor
- RuleEngine
- IdGenerateService
- PatchService
- PropertyParserService
- ValidationService

请先重点实现 MVP：
1. 拖拽导入 XML
2. 流式扫描 XML
3. 表格预览
4. 加载模板 JSON
5. 导入 Excel 生成任务列表
6. 预览新增结果
7. 执行新增模式
8. 导出单行 XML 新增片段

代码必须尽量完整，不要只给伪代码。
```

---

# 22. 最终总结

该工具最终目标是：

```txt
让游戏策划通过模板和 Excel 快速批量生成、修改、校验大型 XML 配置数据。
```

核心价值：

```txt
1. 大 XML 不崩溃
2. 多表关系不手填
3. ID 不重复
4. Excel 批量驱动
5. 模板可视化配置
6. 任务可预览
7. 新增行可直接复制粘贴
8. Patch 修改可重复定位
```

本需求文档是最终 V3 版本，应作为 Claude 开发 GameDataEditor 的主要输入。
