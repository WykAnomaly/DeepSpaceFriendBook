# PhoneDTMF：电话 DTMF 按键系统

## 1. 目标

给原版电话增加 DTMF 输入能力：

- 通话接通后，玩家可以按数字键 / 小键盘 / 电话 UI 数字按钮；
- 输入不直接绑定具体功能，而是原样交给其他模组注册的回调；
- DTMF 模组不解析、不拼接、不判断业务语义；
- 其他模组可以自行决定：记录代码、接续下一段 `Dialogue`、改数值、下订单、挂断。

DTMF 模组本身不依赖 `DeepSpaceFriendBook`；`DeepSpaceFriendBook` 以它为前置。

## 2. 文件与安装

源项目：

`C:\Users\Wyk\Downloads\mod\work\PhoneDtmf`

程序集：

`PhoneDTMF.dll`

Manifest：

`phone_dtmf`

安装目录：

`D:\Steam\steamapps\common\Probably Stolen\Mods\PhoneDTMF`

Manifest 中的前置为空；`DeepSpaceFriendBook` 的 manifest 通过：

```xml
<Prerequisites>
  <Mod>phone_dtmf</Mod>
</Prerequisites>
```

把它作为前置。

## 3. 核心类型

### 3.1 `DtmfDialogue`

```csharp
public class DtmfDialogue : Dialogue
{
    public Action<string> OnCode;

    public DtmfDialogue(string speaker, string text, Action<string> onCode);

    public void HandleCode(string code);
}
```

- 继承原版 `Dialogue`；
- `OnCode` 收到的是玩家输入的原始代码字符串；
- 仍可使用原版 `choices`，鼠标选项与 DTMF 数字键可以共存；
- `HandleCode` 只转发，不关心实现。

### 3.2 `DtmfApi.Register`

```csharp
DtmfApi.Register(
    owner: "your_mod",
    filter: client => ...,
    createDialogue: client => new DtmfDialogue(...),
    onCode: (client, code) => { ... }
);
```

- `owner`：唯一标识，重复注册会 warning 并拒绝；
- `filter`：决定哪些 `StorePhoneClient` 使用这套输入；
- `createDialogue`：呼叫接通时返回初始 `Dialogue`；
- `onCode`：当前对话不是 `DtmfDialogue` 时，收到数字的回调；
- 注册顺序即优先级，第一个 `filter` 匹配的注册生效。

`DtmfApi.CurrentContact` 可取得当前通话对应的 `StorePhoneClient`。

## 4. 生命周期

### 4.1 接通

`StorePhoneClient.GetCallDialog()` 的后置补丁：

1. 按注册顺序找第一个匹配的注册；
2. 调 `createDialogue(client)`；
3. 用返回的 `Dialogue` 替换原版电话对话；
4. 如果返回 `DtmfDialogue`，后续数字走它的 `HandleCode`；
5. 如果返回普通 `Dialogue`，后续数字走注册的 `onCode`。

### 4.2 输入

`PhoneUIManager.PressNumber(int)` 的前置补丁：

- 没有激活注册 → 放行，保持原版拨号；
- `number < 0`（挂断键）→ 放行；
- 有激活注册 → 把数字原样交给 `DtmfApi.Handle`，并阻止原版拨号。

因此：

- 键盘 `Keypad0–9`；
- 电话 UI 的 `PhoneButton`（最终都调用 `PressNumber`）；

都会进入同一入口。

### 4.3 结束

`PhoneUIManager.OnPhoneDialogEnd` / `CloseUI` 的前置补丁清空当前注册。

## 5. 行为语义

- DTMF 累计按键，**停止输入 3 秒后**把完整字符串交给注册方（如 `"12"`、`"103"`）；
- 多级代码、返回、确认等逻辑由注册方自己实现；DTMF 只负责 3 秒静默确认；
- 注册方可以记录所有输入，例如：

```csharp
List<string> codes = new List<string>();

DtmfApi.Register("your_mod", filter,
    client => new Dialogue().SetText(name, "按 1 订货，按 0 挂断"),
    (client, code) => {
        codes.Add(code);
        if (code == "0") PhoneUIManager.Instance.OnPhoneDialogEnd();
    });
```

- 注册方接续下一段对话：

```csharp
DialoguePhoneUIManager.Instance.StartDialogue(nextDialogue);
```

- 注册方挂断：

```csharp
PhoneUIManager.Instance.OnPhoneDialogEnd();
```

## 6. DeepSpaceFriendBook 的接入

`DeepSpaceFriendBook` 通过反射调用 `DtmfApi.Register`，不编译期引用 `PhoneDTMF.dll`。

注册内容：

- `filter`：`StorePhoneClient.alias` 以 `rr_phone_` 开头；
- 初始对话：
  > 按 1 预约到店，按 3 调查员服务，按 0 挂断。
- `onCode`：
  - `1`：设置 `profile.summonedDay = 今天 + 1`，提示，挂断；
  - `3`：只有调查员副业可用，调用 `Phone.DoInvestigation`，提示，挂断；
  - `0`：挂断；
  - 其他：提示“没有这个服务”。

## 7. 构建

```powershell
cd C:\Users\Wyk\Downloads\mod\work\PhoneDtmf
dotnet build -c Release -p:SkipInstall=true
Copy-Item bin\Release\PhoneDTMF.dll "D:\Steam\steamapps\common\Probably Stolen\Mods\PhoneDTMF\" -Force
Copy-Item manifest.xml "D:\Steam\steamapps\common\Probably Stolen\Mods\PhoneDTMF\" -Force
```

`DeepSpaceFriendBook` 需要重新构建并部署，确保 manifest 带 `phone_dtmf` 前置。

## 8. 当前限制

- 只拦截数字 `0–9`；原版键盘没有 `*` / `#` 输入，未做 `*`/`#` 语义；
- 以 3 秒无输入作为“输入完毕”；输入期间 `statusDisplay` 显示 `输入：...`。
- 输入不匹配时是否提示、是否重新显示菜单，由注册方决定；
- 一个联系人同时只保留第一个匹配的注册；
- 没有 DTMF 音效；按键音仍走原版电话按钮音效；
- `DtmfDialogue.OnCode` 为空时不会自动回退到注册的 `onCode`，注册方需要自行保证二选一。
