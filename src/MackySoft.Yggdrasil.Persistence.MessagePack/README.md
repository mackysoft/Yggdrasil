# MackySoft.Yggdrasil.Persistence.MessagePack

Yggdrasil の Definition と制御状態を MessagePack 4 の通常の入口から読み書きする Formatter を提供します。Core を直接参照し、`netstandard2.1` と `net10.0` を対象とします。

## 制御状態の保存と読み込み

```csharp
using MackySoft.Yggdrasil.Persistence.MessagePack;
using MackySoft.Yggdrasil.Runtime;
using MackySoft.Yggdrasil.Runtime.State;
using MessagePack;

var options = new MessagePackSerializerOptions(MessagePackFormatterFactory.Combine(
    YggdrasilMessagePackFormatterFactory.Instance, MessagePackFormatterFactory.DefaultAot));

byte[] bytes = MessagePackSerializer.Serialize(runner.CaptureState(), options);
var state = MessagePackSerializer.Deserialize<BehaviorRunnerControlState>(bytes, options);
var result = tree.RestoreRunner(state);
```

`BehaviorRunnerControlState` は `State` と `RunningPath` の二つの名前付き項目を持つ map として保存します。`State` は整数、`RunningPath` は子番号の整数配列です。複数個体の状態も通常の配列として読み書きできます。利用側の保存モデルのメンバーとして配置する場合も、同じ設定を使用します。

制御状態の保存には、Task の型や処理、設定のシリアライズは不要です。コード側の Tree では型 Task と delegate の両方を使用でき、Task ごとの保存登録は必要ありません。読み込みは制御状態の値を作るだけで、Runner の生成や実行を行いません。

## 定義データの保存と読み込み

編集した定義データを正本とする用途では、`BehaviorTreeDefinition<TContext>` を独立して読み書きします。

```csharp
var definitionOptions = new MessagePackSerializerOptions(MessagePackFormatterFactory.Combine(
    YggdrasilMessagePackFormatterFactory.ForDefinitions(typeof(MoveTask), typeof(int)),
    MessagePackFormatterFactory.Default));
byte[] bytes = MessagePackSerializer.Serialize(definition, definitionOptions);
var loaded = MessagePackSerializer
    .Deserialize<BehaviorTreeDefinition<NpcContext>>(bytes, definitionOptions);
var tree = loaded.Compile(resolver);
```

定義の読み込みは Task を生成・実行しません。Task は明示的な Compile で解決します。`ForDefinitions` には定義が参照する Task と固定引数の型を列挙します。登録のない型名は保存時と読み込み時の両方で拒否します。ユーザー定義の固定引数には通常の MessagePack 属性や Formatter を使用します。

既定の Task source Formatter は型 Task を扱い、delegate を含む定義の保存は拒否します。利用側が delegate の識別と読み込み方法を定める場合は、`BehaviorTaskSource` 用の独自のファクトリーを `ForDefinitions` より前へ追加します。

Formatter の例外は MessagePack の例外契約に従います。ファイルの読み書き、ゲーム版による復元方法の選択、個体との対応付けは利用側が管理します。
