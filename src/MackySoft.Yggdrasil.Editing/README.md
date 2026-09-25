# MackySoft.Yggdrasil.Editing

`MackySoft.Yggdrasil.Editing` は、継続して操作する編集文書と、完成済み定義をコードから編集する API を提供します。Core だけを参照し、Task の生成、画面描画、Runner の更新、ファイル入出力はホストが行います。

## 文書を編集して内容を固定する

`BehaviorTreeDocument<TContext>.Create(historyCapacity: 128)` で空から作り、`Open(definition, historyCapacity: 128)` で既存定義から開きます。Task の配置には Core の `BehaviorTaskContracts<TContext>` で選択した契約を使います。文書は空、未接続ノード、未入力引数を保持できます。

画面と Inspector は `BehaviorNode<TContext>` を保持し、その位置、親、子、設定を読み取れます。`IsInDocument` は文書への所属を表し、未接続のノードでも true です。通常の編集、ドラッグの取消、移動の Undo／Redo、内容の固定を通して、既存 Node の参照は変わりません。

```csharp
var document = BehaviorTreeDocument<NpcContext>.Open(definition);
var changed = document.SetArguments(waitNodeId, 2f);
if (changed.IsSuccess)
{
    var saved = document.CaptureSnapshot();
    var executable = saved.GetDefinition();
    if (executable.IsSuccess)
    {
        var compiled = executable.Value!.Compile();
        runner.RequestUpdate(compiled);
    }
    else
    {
        ShowDiagnostics(executable.Diagnostics);
    }
}
else
{
    ShowDiagnostics(changed.Diagnostics);
}
```

`CaptureSnapshot` はセーブボタンなどの明示操作で呼びます。未完成でも内容の固定は成功し、`GetDefinition` は取得時に確定した実行不可診断を返します。完成した場合は固定済み Definition を返します。以後の編集で snapshot は変化せず、`Open(snapshot)` から再編集できます。位置だけの変更では Definition と RevisionId を更新しません。文書 snapshot のファイルへの永続化は提供しません。

`Open`、`CaptureSnapshot`、`AddComposite`、引数値を渡さない `AddTask` は値を直接返します。`SetPosition`、`Disconnect`、`ClearArguments`、`Remove` は戻り値を持ちません。接続候補や設定値の検証には `BehaviorResult` を使い、上の例の `ShowDiagnostics` はホストが画面へ表示する処理です。移動中・通知中への不正な再入や、終了済み Editor の使用は例外になります。

## ドラッグと履歴

`TryBeginNodeMove` で取得した値型の `NodeMoveHandle` を使い、`TryUpdateNodeMove` で位置、親、兄弟順序を更新します。`TryCommitNodeMove` は一回のドラッグを履歴一件にし、`TryCancelNodeMove` は開始時点へ戻します。移動中の snapshot 取得は拒否します。

`Changed` は変更後の状態を通知します。`BehaviorDocumentChangeKind.Move` は座標、親、兄弟順序の移動を表し、`PositionChanged` と `HierarchyChanged` は実際に変わった内容を示します。`OldParentId` と `NewParentId` は対象ノードの変更前後の親を表します。ルートの選択では親子関係が変化せず、両方とも null です。

文書と通知購読の準備後、移動開始、更新、確定、取消、移動の `TryUndo`／`TryRedo` はライブラリによる managed メモリの割り当てなしで実行できます。通知先の処理はホストが管理します。履歴は作成時の固定容量を使い、超過時は最古の操作を破棄します。容量 0 は履歴を保持しません。

固定設定は Node の宣言型に合う新しい値を `SetArguments` へ渡します。渡した設定と参照先を後から直接変更しないでください。`ClearArguments` による未入力と、入力値としての null は区別します。

## 型付き Task 設定

宣言済みの引数型が分かる画面は、`GetTaskNode<TArgs>` で同じ `BehaviorNode<TContext>` を型付きに扱えます。型付き操作も通常の Document 操作と同じ履歴と通知を使います。

```csharp
var wait = document.GetTaskNode<float>(waitNodeId);
wait.SetArguments(2f);
float seconds = wait.GetArguments();

// wait.SetArguments("two seconds"); // コンパイルできません。
```

Node が削除された後や別の Document に属する Node を通じた操作は例外になります。動的な入力値を検証して診断を表示する画面は、既存の `SetArguments(NodeId, object?)` を使います。

## 編集データから文書を開く

外部で組み立てた編集データは `BehaviorNodeSnapshot<TContext>.Create` と `BehaviorTreeDocumentSnapshot<TContext>.Create` で検証してから開きます。後者は重複した NodeId、未知の子、複数親、循環、Task 契約と引数型の不整合を診断として返します。未完成の文書は開けます。

```csharp
BehaviorResult<BehaviorTreeDocumentSnapshot<NpcContext>> captured =
    BehaviorTreeDocumentSnapshot<NpcContext>.Create(treeId, rootId, changeNumber, nodes);

if (captured.IsSuccess)
{
    BehaviorTreeDocument<NpcContext> document = BehaviorTreeDocument<NpcContext>.Open(captured.Value!);
}
else
{
    ShowDiagnostics(captured.Diagnostics);
}
```

この境界は編集データだけを扱い、Task 個体、Runner、保存形式を生成しません。

## 完成済み定義を一度編集する

```csharp
using MackySoft.Yggdrasil.Editing;

var revised = definition.Edit(editor =>
{
    editor.SetArguments(waitNodeId, 2f);
});
```

`Edit` は文書と共通の編集処理を使い、全体が成功した場合だけ新しい Definition を返します。`Insert` と `Replace` は新しい NodeId を持つ部分木を作り、`Move` は既存 NodeId と TaskConfigurationRevisionId を維持します。`SetArguments` は NodeId を保持し、設定を変更した版を TaskConfigurationRevisionId にします。

`BehaviorTreeHistory<TContext>` は完成済み Definition を選び直す履歴です。`TryUndo()`／`TryRedo()` は移動できた場合に true を返し、`Current` から選択中の Definition を取得します。新しい版や Runner の状態は生成しません。
