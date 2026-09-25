# MackySoft.Yggdrasil

Yggdrasil は、条件と行動をビヘイビアツリーとして構成し、実行する .NET Standard 2.1 ライブラリです。定義と Task の処理を共有し、独立した実行ごとに Runner が制御状態を保持します。

## 基本的な使い方

```csharp
using MackySoft.Yggdrasil.Compilation;
using MackySoft.Yggdrasil.Construction;
using MackySoft.Yggdrasil.Definitions;
using MackySoft.Yggdrasil.Execution;
using MackySoft.Yggdrasil.Runtime;

BehaviorTreeDefinition<NpcContext> definition = BehaviorTree.Define<NpcContext>(builder =>
{
    builder.Sequence(sequence =>
    {
        sequence.Condition<HasAttackTarget>();
        sequence.Action<Attack>();
    });
});

CompiledTree<NpcContext> tree = definition.Compile();
BehaviorTreeRunner<NpcContext> first = tree.CreateRunner();
BehaviorTreeRunner<NpcContext> second = tree.CreateRunner();
try
{
    first.Tick(firstContext);
    second.Tick(secondContext);
}
finally
{
    first.Shutdown(firstContext);
    second.Shutdown(secondContext);
}
```

## 定義と Task

`BehaviorTreeDefinition<TContext>` は TreeId、RevisionId、任意の ParentRevisionId、Root を持つ確定した定義です。ノードは Task の指定、固定引数、TaskConfigurationRevisionId、子の順序を保持します。固定引数には通常のクラスも使用できます。渡した設定は変更せず、編集時は新しい値を渡します。

`IBehaviorAction<TContext>` は `Tick(in BehaviorTaskContext<TContext>)` で Success、Failure、Running を返します。`IBehaviorCondition<TContext>` は `Evaluate(in BehaviorTaskContext<TContext>)` で条件の成否を返します。固定引数を受け取る場合は、それぞれの `TArgs` 付きインターフェースを使用します。`BehaviorTaskContext<TContext>` は、評価や中断の呼び出しに対する利用側の Context と NodeId を渡します。

Task と実行用 delegate は複数の Runner で共有します。個体別の可変状態は自身のフィールドや closure に保持せず、Context を通して利用側のモデルを参照します。状態宣言マーカーや保存への参加宣言は必要ありません。ゲーム上の行動の意味、時間進行、対象個体と Runner の対応は利用側が管理します。

固定引数の宣言型が分かっている場合は `Arguments.GetValue<T>()` を呼びます。値型の結果をボックス化せずに取得できます。型を動的に扱う `Arguments.GetValue()` は、値型を独立したボックスとして返します。参照型の設定は共有します。

`BehaviorTaskContracts<TContext>` は Task を生成せず、型が提供する Action／Condition と引数宣言型を照会します。動的 Builder は Task 型、宣言型、object 値を受け取り、型付き Builder と同じ条件で検証します。

## コンパイルと共有

`Compile()` は親子関係、実行経路、Task の呼び出しを準備します。型 Task は public の引数なしコンストラクターで生成します。外部サービスが必要な Task は `Compile(resolver)` に `IBehaviorTaskResolver` を渡します。`ResolveTask(Type)` は指定された型の実装を返し、既存の共有インスタンスも使用できます。`BehaviorTaskResolvers.Create(resolveTask)` で利用側の解決処理を渡せます。

一つの Compile では同じ Task 型を一度だけ解決し、配置ごとの固定引数を別々に渡します。`CreateRunner()` は制御状態だけを作り、Task の生成や実行を行いません。Compile は Task の Tick・Evaluate・Abort を呼びません。

Task と注入サービスの外部資源は利用側が管理します。Runner は Task、resolver、Context、注入サービスを Dispose しません。共有している全実行の終了後に、利用側の所有者が必要な資源を解放します。

## 実行と中断

`Tick(context)` は Success、Failure、Running を返します。Sequence は実行中の子から再開し、Selector は成功または実行中になる子を選びます。ReactiveSelector は優先順位を再評価し、When は条件が成立する間に子を実行します。

条件の喪失や枝の切り替えで実行中の部分木から離れる場合は、`IBehaviorAbortable<TContext>` を実装した Task へ、子から親の順に BranchChanged を一度ずつ通知します。自然に成功・失敗した Task には中断を通知しません。

`Abort(context)` は実行中の Task へ中断を通知し、制御状態を初期化して Ready に戻します。`Shutdown(context)` は実行中の Task へ RunnerStopped を通知し、Runner を終了します。通知に失敗しても残りの通知を試み、最後に AggregateException で報告します。Running 以外の Runner は `Dispose()` でも終了できます。

中断通知は利用側のゲーム操作を自動的に巻き戻しません。処理を取り消すか、予約を維持するかは Task とゲーム側の規則で決めます。

`CreateRunner()` と `RequestUpdate(candidate)` で、対象ツリーの深さと評価記録数に応じた作業領域を確保します。通常の Tick は初回、条件喪失、枝の切り替え、準備済みの定義更新を含め、ライブラリ内部のマネージドヒープ割り当てを行いません。Task・delegate・Context 側の処理や、例外発生時の障害診断はこの範囲に含みません。

`Trace` は直前の Tick のノード評価順と結果を `ReadOnlySpan<BehaviorNodeTrace>` で返します。getter、添字による要素取得、`foreach` は割り当てを行いません。要素数は `Length` で取得します。このビューは次の Runner 操作までに読み取ってください。記録を残す場合は各 `BehaviorNodeTrace` を値として取得すると、後の Tick や定義更新、終了で変化しません。ノードの識別情報は CompiledTree で共有し、Runner は各評価の結果を保持します。

## 実行中の定義更新

`RequestUpdate(candidate)` は準備済みの CompiledTree を受け取り、次の Tick 開始時に適用します。現在と同じ TreeId が必要です。共通の NodeId ではノードの種類、Task 型と呼び出し契約、delegate を維持します。編集による Task の置き換えには新しいノード識別子を使用します。

実行の継続は、ノードと祖先の実行条件、TaskConfigurationRevisionId、固定引数 wrapper の参照同一性から判定します。継続できない部分木には RevisionChanged を通知します。子の順序が変わった場合は、継続する子の識別子から新しい位置を求めます。

別個に読み込んだ定義も更新候補にできます。ただし、識別子や設定値が等しいだけでは、実行中の経路を継続できる保証にはなりません。

## 状態の取得と復元

コードで定義するツリーは、そのコードを正本とします。`CaptureState()` は `BehaviorRunnerControlState` を返し、Ready／Running を表す `State` と、ルートから実行中の Action までの子番号の列 `RunningPath` を保持します。Tree の構造、Task、固定設定、Context は含みません。

```csharp
var tree = CreateBehaviorDefinition().Compile(resolver);
var state = runner.CaptureState();
var result = tree.RestoreRunner(state);
```

`RestoreRunner(state)` は、利用側が正本から用意した Tree に対して経路を検証し、成功時に独立した Runner を返します。Task の生成・実行・中断は行いません。`RunningPath` はコンパイル内部の位置や NodeId に依存せず、各親ノードに対する子番号を表します。Ready は空の経路です。Running の経路は Action に到達する必要があり、ルートが Action の場合も空の経路になります。

状態取得は Tick を進めず、取得済みの値は元の Runner の進行や終了後も使用できます。適用待ちの定義更新がある場合は取得を拒否します。通常の Tick で更新を適用した後に取得してください。Sequence、Selector、ReactiveSelector の継続先は実行経路から決まります。

利用側はゲーム状態と制御状態を同じ時点で取得し、復元後のモデルを Context から参照します。複数個体では制御状態を通常の配列に保存し、個体との対応と全件検証後の公開を利用側で管理します。

制御状態は復元先 Tree の版を識別しません。ツリーを変更したゲーム版へのロードで実行位置を戻すか、ゲーム状態を維持して新しい Runner で再評価するかは利用側が選択します。経路検証は、異なる版でも行動の意味が同じであることまでは保証しません。

編集した行動定義そのものを正本とする用途では、Definition を独立して保存できます。利用側が明示的に読み込み・Compile し、その Tree を実行や制御状態の復元に使用します。

## 失敗と障害状態

Define、BuildNode、Compile、CreateRunner は値を直接返します。引数や操作手順の違反は例外です。Builder の操作に失敗した場合は、callback 内で例外を捕捉しても構築全体が失敗します。利用側 callback と Task 解決の例外は元の原因とスタックを維持して伝播します。

`BehaviorResult` は、不正な定義や保存状態の検証結果に使用します。失敗した結果の Value は取得できません。Diagnostics で理由と、判明しているノードの位置を確認します。

Task 評価や中断通知の例外は通常の Failure に変換しません。Runner は一次例外と中断中の二次例外を記録し、対象の Task へ NodeFault を一度ずつ通知して、制御状態を破棄します。一次例外は元のスタックで再送出します。Abort の fault 引数は NodeFault の場合だけ non-null です。

Faulted の Runner は診断取得と終了だけを受け付けます。続行する場合は利用側が新しい Runner を作成します。

## 関連パッケージ

| パッケージ | 用途 |
| --- | --- |
| [Editing](https://github.com/mackysoft/Yggdrasil/blob/master/src/MackySoft.Yggdrasil.Editing/README.md) | 定義の編集、編集文書、操作履歴 |
| [MessagePack](https://github.com/mackysoft/Yggdrasil/blob/master/src/MackySoft.Yggdrasil.Persistence.MessagePack/README.md) | 定義と保存モデルのシリアライズ |
