# 想修改软件，从这里开始

如果你想改一个按钮、加一种 Excel 列名，先从下面表格找对应文件。在编辑器里搜函数名（函数就是做一件具体事情的一段代码），通常比从第一行开始读更快。

|想改什么|打开哪个文件|搜哪个名字|
|---|---|---|
|首页和全量统计画什么|[Studio.cs](src/Studio.cs)|`DrawHome` 画关注卡片，`DrawAnalysis` 画统计，`ChangeFont` 调字号|
|字体、颜色、图表线条|[StudioTheme.cs](src/StudioTheme.cs)、[ChartView.cs](src/ChartView.cs)|从 `TypeKit` 找字体，从 `ChartInk` 看图表怎么绘制|
|识别 Excel 表头|[ExcelImport.cs](src/ExcelImport.cs)|`DetectHeader` 找表头在哪一行，`Guess` 猜每列用途，`Plan` 检查每一行|
|从网页取岗位|[VisitorSource.cs](src/VisitorSource.cs)、[StudioImport.cs](src/StudioImport.cs)|`Supports` 判断网址，`Fetch` 取一页，`Parse` 和 `Map` 把返回内容变成岗位|
|保存关注、比较两次人数|[Store.cs](src/Store.cs)、[Alerts.cs](src/Alerts.cs)|`Watch` 保存关注，`Evaluate` 判断本轮是否生成提醒|
|修改偏好评分|[Model.cs](src/Model.cs)、[StudioDecision.cs](src/StudioDecision.cs)|`Decision.Score` 算分，`DrawSensitivityPanel` 画调整权重后的变化|
|调整后台更新和手机提醒|[StudioResident.cs](src/StudioResident.cs)、[Worker.cs](src/Worker.cs)、[Platform.cs](src/Platform.cs)|`ResidentTick` 判断何时启动检查，`Worker.Main` 执行一轮，`PhonePush.Send` 提交通知|
|修改安装步骤或程序启动|[Setup.cs](src/Setup.cs)、[Program.cs](src/Program.cs)|`Install` 写入程序，`Program.Main` 打开软件|

## 跟着一条记录走

```text
点击“导入”（MainForm.Import）
  ├─ ExcelImportDialog → ExcelImport.Open / DetectHeader / Plan → 逐行得到岗位
  └─ WebsiteImport → RunWebsite → VisitorSource.Fetch / Parse → 逐页得到岗位
                          ↓
                 Collector.Collect 核对数量、重复岗位和完整性
                          ↓
                 保存本轮记录，Alerts.Evaluate 检查关注岗位
                          ↓
                 MainForm.LoadData 读最近记录，DrawHome 画趋势
                          ↓
                 后台 DeliverNotifications 按设置发送待发提醒
```

例如，上次记录 A01 为 12 人，这次是 15 人，完整读取后应显示增加 3 人。如果这次来源没有给人数，应该显示未知。测试时要同时试“人数上涨”“人数下降”“人数为空”，否则一个简单的改动也可能把“未知”画成“零人”。

## 第一次动手的例子

假设你的 Excel 把“岗位代码”写成“内部职位号”。打开 `src/ExcelImport.cs`，找到 `Aliases` 中 `Id` 对应的列名，把“内部职位号”加进同一组。拿一张只有两行虚构岗位的表试一次，看看预览能否把这一列认成岗位代码。遇到列名不明确的情况，给使用者保留手动选择的机会。

添加另一个网站时，从 `IAdapter` 开始读。新规则要能识别指定页面、取回一页和总数、把源站的编号及人数对上软件字段。按新来源分别接入前台导入和后台复查，再用虚构响应测试缺页、重复编号和人数为空。只扩大可接受的网址范围，原来的字段读取规则并不会自动适配。

## 在自己的电脑上运行

需要 64 位 Windows 10/11、Windows PowerShell 和系统的 .NET Framework 4.x 编译器。在仓库根目录打开 PowerShell，依次运行：

```powershell
.\build.ps1 -Test
.\release\岗位雷达.exe
```

第一条命令会编译软件并运行测试。看到 `0 failed` 表示没有测试失败，`blocked` 表示环境限制导致某项没有验证。每次测试的虚构数据库和报告保存在 `work/`。测试个人功能时，给本次测试单独的数据目录：

```powershell
.\release\岗位雷达.exe --data .\work\my-demo --resident-test
```

要制作安装包，运行 `.\package.ps1`，结果在 `release/岗位雷达安装.exe`。发布附件的英文名是 `JobRadar-Setup-x64.exe`。更新代码时提交源码和必要说明即可，GitHub 会编译并保存供检查的安装包。维护者实机验收后，在 Releases 上传安装包和校验文件。

## 提交改动

先记录能重现问题的最短步骤。例如“Excel 第三行是表头，预览却选了第二行”。在自己的副本里修改，跑完相关检查，再发起 Pull Request（请求把修改合并进来）。写清原来会怎样、现在会怎样、你怎样验证。
