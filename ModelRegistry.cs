using System;
using System.Collections.Generic;
using System.Linq;

namespace DiscordAIBot
{
    public enum ApiProvider
    {
        LmStudio,
        GoogleAiStudio, // 当面残置（現在は未使用のモデルエントリ無し）
        VertexGemini,
        VertexGrok,
        OpenAi
    }

    public struct ModelMetadata
    {
        public string DisplayName { get; init; }
        public string ModelId { get; init; }
        public int ContextWindow { get; init; }
        public int MaxOutputTokens { get; init; }
        public string Description { get; init; }
        public bool IsVlm { get; init; }
        public ApiProvider Provider { get; init; }
        // /effortコマンドで選択可能なエフォート段階(実機検証済みの値のみ)。
        // 未指定(null)の場合はProgram.cs側でLow/Medium/Highの3段階にフォールバックする
        public IReadOnlyList<EffortLevel>? SupportedEfforts { get; init; }
        // effort未指定時の段階。未指定(null)ならMedium(DefaultEffortFor参照)
        public EffortLevel? DefaultEffort { get; init; }
        // ローカルモデルでNone(思考なし)を選んだときにreasoning_effortとして送る値。
        // null ならreasoning_effortを送らずchat_template_kwargsのenable_thinking:falseで止める(Qwen3.8系)。
        // Qwen4はテンプレートが段階(xhigh/high/low/off)で思考を切り替えるため"off"を送る(104)
        public string? NoneReasoningEffort { get; init; }
    }

    public static class ModelRegistry
    {
        // セキュリティ対策として、デフォルトは課金の発生しないローカルモデルとする。
        // クラウドモデルは/modelコマンドで都度明示的に選択する運用（アカウント乗っ取り等の
        // リスクを踏まえ、既定で高コストなクラウドモデルが有効にならないようにする）
        // 2026-10-22にGemma-4-12BからTernary Bonsai 2 27Bに変更(ユーザー指定)
        public const string DefaultModelId = "ternary-bonsai-2-27b";

        public static readonly Dictionary<string, ModelMetadata> AvailableModels = new()
        {
            {
                // Qwen3.8-27BをPrismMLが3値の重みに作り直したもの(PQ2_0、7.21GB)。全部GPUに載る(082)。
                // VRAMに余裕を持たせるため、文脈長を160Kから128Kに下げた(2026-11-29、101)。
                // 長く考え込みやすい(モデルカードの既知の不具合)ためMaxOutputTokensは無制限のまま。
                // ツール呼び出しの出力が崩れることがあるが、ハブはローカルにtoolsを送らないので影響なし
                "ternary-bonsai-2-27b",
                new ModelMetadata
                {
                    DisplayName = "Ternary-Bonsai-2-27B",
                    ModelId = "ternary-bonsai-2-27b",
                    ContextWindow = 131072,
                    MaxOutputTokens = -1,
                    Description = "デフォルトモデル-長文用(128K)-短い文脈で約66tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio,
                    // テンプレートはQwen3.8と同じ(low/medium/xhigh)。llama-swap側の既定もlow
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.Medium, EffortLevel.XHigh },
                    DefaultEffort = EffortLevel.Low
                }
            },
            {
                "google/gemma-4-12b-qat",
                new ModelMetadata
                {
                    DisplayName = "Gemma-4-12B-VLM",
                    ModelId = "google/gemma-4-12b-qat",
                    ContextWindow = 32768,
                    MaxOutputTokens = -1,
                    Description = "日常会話用-約70tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio
                }
            },
            {
                "gemma-4-e4b-uncensored-hauhaucs-aggressive",
                new ModelMetadata
                {
                    DisplayName = "Gemma-4-E4B-Uncensored",
                    ModelId = "gemma-4-e4b-uncensored-hauhaucs-aggressive",
                    ContextWindow = 131072,
                    MaxOutputTokens = -1,
                    Description = "フィルタ緩和モデル-日常会話用-約130tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio
                }
            },
            {
                // GSQ-RCO IQ3_XXSを全部GPUに載せて動かす(MTPなし)。56Kでは入力の読み込みが遅くなったため、
                // 文脈長を32Kに下げてIDもqwen3.8-27b-56kから変更し、8KのMTP版(qwen/qwen3.8-27b)は
                // 廃止した(2026-11-29、101)
                "qwen3.8-27b-32k",
                new ModelMetadata
                {
                    DisplayName = "Qwen3.8-27B-32K",
                    ModelId = "qwen3.8-27b-32k",
                    ContextWindow = 32768,
                    MaxOutputTokens = -1,
                    Description = "難問推論・設計用(32K)-約43tok/sec(埋めると約36) (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio,
                    // llama-swap側のテンプレートが受ける段階(low/medium/xhigh)と、思考を止めるNone
                    // (enable_thinking:false)。既定はllama-swap側と同じLow(LM Studio時代と同じ)(082)
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.Medium, EffortLevel.XHigh },
                    DefaultEffort = EffortLevel.Low
                }
            },
            {
                // Qwen3.6-35B-A3Bから入れ替え(2026-10-22)。同じ設定で速さ・回答試験・思考の短さの全部で上だった。
                // テンプレートは思考のオン・オフだけ(段階なし)。過去の思考も履歴に残すので長い会話では文脈を多めに使う
                "ornith-1.5-35b-a3b",
                new ModelMetadata
                {
                    DisplayName = "Ornith-1.5-35B-A3B",
                    ModelId = "ornith-1.5-35b-a3b",
                    ContextWindow = 65536,
                    MaxOutputTokens = -1,
                    Description = "MoE型-速さ用(64K)-約66tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio
                }
            },
            {
                // 2026-12-04公開のQwen4-35B-A3B(Apache-2.0、MoE・画像対応)。unsloth UD-IQ4_XSにMTPを付けて動かす。
                // 3つとも同じGGUFで、違うのは文脈長とGPU/CPUの振り分けだけ(104)。速さはデスクトップ側の計測
                "qwen4-35b-a3b",
                new ModelMetadata
                {
                    DisplayName = "Qwen4-35B-A3B",
                    ModelId = "qwen4-35b-a3b",
                    ContextWindow = 131072,
                    MaxOutputTokens = -1,
                    Description = "汎用MoE-長文用(128K)-約57tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio,
                    // テンプレートが受けるのはxhigh/high/low/offだけ(mediumなどは400)。llama-swap側の既定はlow
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.High, EffortLevel.XHigh },
                    DefaultEffort = EffortLevel.Low,
                    NoneReasoningEffort = "off"
                }
            },
            {
                "qwen4-35b-a3b-64k-fast",
                new ModelMetadata
                {
                    DisplayName = "Qwen4-35B-A3B-64K-Fast",
                    ModelId = "qwen4-35b-a3b-64k-fast",
                    ContextWindow = 65536,
                    MaxOutputTokens = -1,
                    Description = "汎用MoE-速さ用(64K)-約62〜66tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio,
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.High, EffortLevel.XHigh },
                    DefaultEffort = EffortLevel.Low,
                    NoneReasoningEffort = "off"
                }
            },
            {
                // VRAM・RAMを空けたいとき用(VRAM全体で約7.9GB)
                "qwen4-35b-a3b-64k-lite",
                new ModelMetadata
                {
                    DisplayName = "Qwen4-35B-A3B-64K-Lite",
                    ModelId = "qwen4-35b-a3b-64k-lite",
                    ContextWindow = 65536,
                    MaxOutputTokens = -1,
                    Description = "汎用MoE-軽め(64K)-約57〜61tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio,
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.High, EffortLevel.XHigh },
                    DefaultEffort = EffortLevel.Low,
                    NoneReasoningEffort = "off"
                }
            },
            {
                "ornith-1.5-9b",
                new ModelMetadata
                {
                    DisplayName = "Ornith-1.5-9B",
                    ModelId = "ornith-1.5-9b",
                    // (LM Studio時代の記録)`/api/v0/models`の理論上限は262144だが、qwen3.8-27bの前例(023)を
                    // 踏まえ理論値は採用せず、ユーザーのデスクトップPCで実際にロードされている値
                    // (loaded_context_length=65536、ユーザー申告と一致)を登録
                    ContextWindow = 65536,
                    MaxOutputTokens = -1,
                    Description = "コーディング特化モデル-約100tok/sec (画像対応 / ローカル推論)",
                    IsVlm = true,
                    Provider = ApiProvider.LmStudio
                }
            },
            {
                // Gemini 3.8 Flashの後継(100)。単価はFlashと同額
                "gemini-4-hydrogen",
                new ModelMetadata
                {
                    DisplayName = "Gemini 4 Hydrogen",
                    ModelId = "gemini-4-hydrogen",
                    ContextWindow = 1048576,
                    // XHIGHでは思考で8192を使い切るおそれがあるため、Carbonと同じ32,000とした
                    MaxOutputTokens = 32000,
                    Description = "高速・長文脈モデル (Vertex AI)",
                    IsVlm = true,
                    Provider = ApiProvider.VertexGemini,
                    // MINIMALは実機で拒否(400)、XHIGHは受理(100)。Carbonと違いXHighまでの4段階
                    SupportedEfforts = new[] { EffortLevel.Low, EffortLevel.Medium, EffortLevel.High, EffortLevel.XHigh }
                }
            },
            {
                "gemini-4-carbon",
                new ModelMetadata
                {
                    DisplayName = "Gemini 4 Carbon",
                    ModelId = "gemini-4-carbon",
                    ContextWindow = 1048576,
                    // 旧Gemini 3.8 Flash(8192)より推論が深い上位モデルのため、思考で上限を使い切らないよう
                    // OpenAIと同じ32,000とした(Vertexには無料枠の事前ブロックが無く、予約量の制約も無い)
                    MaxOutputTokens = 32000,
                    Description = "Google最上位モデル (Vertex AI)",
                    IsVlm = true,
                    Provider = ApiProvider.VertexGemini,
                    // MINIMAL・XHIGHは実機で拒否(400)を確認(075 Argon、092 Carbon)。3.8 Flashと同じ3段階(Hydrogenは4段階)
                    SupportedEfforts = new[] { EffortLevel.Low, EffortLevel.Medium, EffortLevel.High }
                }
            },
            {
                "xai/grok-4.7",
                new ModelMetadata
                {
                    DisplayName = "Grok 4.7",
                    ModelId = "xai/grok-4.7",
                    ContextWindow = 500000,
                    MaxOutputTokens = 8192,
                    Description = "xAI Grok (Vertex AI / プレビュー)",
                    // xAI公式は画像入力対応だが、VertexGrokProviderが画像をリクエストに含めない実装のため無効
                    IsVlm = false,
                    Provider = ApiProvider.VertexGrok,
                    // Noneは"minimal"にマップ。xhigh・maxはVertex経由では実機で拒否(075、4.6と同じ)
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.Medium, EffortLevel.High }
                }
            },
            {
                "gpt-6.1-sol",
                new ModelMetadata
                {
                    DisplayName = "GPT-6.1 Sol",
                    ModelId = "gpt-6.1-sol",
                    ContextWindow = 1050000,
                    // max_completion_tokensとして送る値。OpenAIでは推論トークンもこの上限に含まれ、
                    // 8192ではeffort=High等で本文が空・途中切れになる実害があった(provisioning/057)。
                    // 公式上限は128,000だが、Program.csの無料枠事前ブロックがこの値を1回分の予約量として
                    // 使うため、大型枠(25万/日)で実際に使える量との兼ね合いで32,000とした
                    MaxOutputTokens = 32000,
                    Description = "OpenAI標準モデル (無料枠 25万トークン/日、Astraと共有)",
                    IsVlm = true,
                    Provider = ApiProvider.OpenAi,
                    // noneは実機で拒否(400)を確認(075)
                    SupportedEfforts = new[] { EffortLevel.Low, EffortLevel.Medium, EffortLevel.High, EffortLevel.XHigh }
                }
            },
            {
                "gpt-6-astra",
                new ModelMetadata
                {
                    DisplayName = "GPT-6 Astra",
                    ModelId = "gpt-6-astra",
                    ContextWindow = 1050000,
                    // 推論トークン込みの上限。6.1 Solと揃えて32,000(理由は6.1 Solのコメント参照)
                    MaxOutputTokens = 32000,
                    Description = "OpenAI最上位モデル (無料枠 25万トークン/日、6.1 Solと共有)",
                    IsVlm = true,
                    Provider = ApiProvider.OpenAi,
                    // noneは実機で拒否(400)を確認(075)
                    SupportedEfforts = new[] { EffortLevel.Low, EffortLevel.Medium, EffortLevel.High, EffortLevel.XHigh }
                }
            },
            {
                "gpt-5.6-luna",
                new ModelMetadata
                {
                    DisplayName = "GPT-5.6 Luna",
                    ModelId = "gpt-5.6-luna",
                    ContextWindow = 1050000,
                    // 推論トークン込みの上限。6.1 Solと揃えて32,000(理由は6.1 Solのコメント参照)
                    MaxOutputTokens = 32000,
                    Description = "OpenAI高速・低コストモデル (無料枠 250万トークン/日)",
                    IsVlm = true,
                    Provider = ApiProvider.OpenAi,
                    // maxのみ実機で拒否(400)を確認。それ以外の5段階は受理される
                    SupportedEfforts = new[] { EffortLevel.None, EffortLevel.Low, EffortLevel.Medium, EffortLevel.High, EffortLevel.XHigh }
                }
            }
        };

        // SupportedEffortsに無い段階を、対応範囲内で最も近い段階に丸める(同距離なら低い方)。
        // チャンネルのeffortはモデルを切り替えても残るため、例えばNoneのままgpt-6.1-solに
        // 切り替えると、そのままでは400になる(075)。SupportedEffortsが未指定のモデルは
        // 各Provider側のクランプに任せ、そのまま返す
        public static EffortLevel ClampEffort(string modelId, EffortLevel requested)
        {
            if (!AvailableModels.TryGetValue(modelId, out var meta) || meta.SupportedEfforts is not { Count: > 0 } supported)
            {
                return requested;
            }
            if (supported.Contains(requested))
            {
                return requested;
            }
            return supported
                .OrderBy(level => Math.Abs((int)level - (int)requested))
                .ThenBy(level => (int)level)
                .First();
        }

        // effort未指定時の段階。モデルにDefaultEffortがあればそれ、無ければ従来どおりMedium
        public static EffortLevel DefaultEffortFor(string modelId) =>
            AvailableModels.TryGetValue(modelId, out var meta) && meta.DefaultEffort is { } level
                ? level
                : EffortLevel.Medium;
    }
}
