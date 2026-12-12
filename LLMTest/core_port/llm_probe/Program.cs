// 연구용 확인 프로그램: 게임이 쓸 실행기(LLM for Unity의 LlamaLib)를 Unity 밖에서 불러 답을 받는다.
// 계획 LLMTest/docs/2026-12-04-llm-unit-choice-plan.md TP-21.
//
// 사용:
//   ProjectL.LlmProbe <모델.gguf> smoke
//   ProjectL.LlmProbe <모델.gguf> replay <요청 폴더> <출력.jsonl> <길> [되풀이 횟수]
//     요청 폴더 = tools/run_llm_compare.py가 남긴 requests/(Ollama 요청 본문 JSON).
//     길 = agent(LLMAgent.Chat) | template(ApplyTemplate + Completion) | nothink(template + 빈 생각 블록)
//   ProjectL.LlmProbe <모델.gguf> serve
//     물음 받기. 표준 입력으로 요청을 한 줄에 하나씩 받아 답을 한 줄에 하나씩 낸다(시뮬레이터 sim/llm_policy.py가 띄운다).
//     요청 줄 = {"id", "system", "user", "schema", "temperature", "seed", "n_predict"}, 끝내기 = {"quit": true} 또는 입력 끝.
//     답 줄 = "@@LLM " + {"id", "ok", "content", "ms", …}. 표시가 없는 줄은 답이 아니다.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UndreamAI.LlamaLib;

namespace ProjectL.Research.LlmProbe
{
    internal static class Program
    {
        private const string EmptyThink = "<think>\n\n</think>\n\n";

        // 물음 받기 모드의 답 줄 앞에 붙이는 표시. 실행기의 다른 출력과 섞여도 답 줄만 가려낼 수 있다.
        private const string ReplyMark = "@@LLM ";

        // 프롬프트 캐시(앞 요청과 같은 앞부분을 다시 계산하지 않음). 환경 변수 LLM_PROBE_CACHE=0이면 끈다.
        private static readonly bool CachePrompt = Environment.GetEnvironmentVariable("LLM_PROBE_CACHE") != "0";

        // 이 프로세스의 ANSI 코드 페이지. app.manifest가 들어가면 65001(UTF-8)이다(2026-12-12 더함, 문장 연구 설계 §10.10).
        [DllImport("kernel32.dll")]
        private static extern uint GetACP();

        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            if (args.Length < 2)
            {
                Console.Error.WriteLine("사용: ProjectL.LlmProbe <모델.gguf> smoke | serve | replay <요청 폴더> <출력.jsonl> <길> [되풀이]");
                return 2;
            }

            string modelPath = args[0];
            Stopwatch watch = Stopwatch.StartNew();
            LLMService llm = new LLMService(modelPath, numGpuLayers: 99, contextSize: 8192);
            llm.Start();
            long loadMs = watch.ElapsedMilliseconds;
            Console.WriteLine($"모델 올림 {loadMs} ms");

            if (args[1] == "serve")
            {
                return Serve(llm, loadMs);
            }

            if (args[1] == "smoke")
            {
                llm.SetCompletionParameters(new JObject { { "temperature", 0 }, { "seed", 42 }, { "n_predict", 40 } });
                watch.Restart();
                string text = llm.Completion("The largest planet of our solar system is");
                Console.WriteLine($"답({watch.ElapsedMilliseconds} ms): {text}");
                return 0;
            }

            if (args[1] == "replay" && args.Length >= 5)
            {
                return Replay(llm, args[2], args[3], args[4], args.Length >= 6 ? int.Parse(args[5]) : 1);
            }

            if (args[1] == "one" && args.Length >= 3)
            {
                return One(llm, args[2], args.Length >= 4 ? int.Parse(args[3]) : 2);
            }

            Console.Error.WriteLine("모르는 모드");
            return 2;
        }

        /// <summary>
        /// 물음 받기. 요청을 한 줄에 하나씩 받아 답을 한 줄에 하나씩 낸다.
        /// 설정과 문법은 에이전트에 걸고 프롬프트 캐시는 끈 채로 묻는다(계획 §7.2에서 같은 입력에 같은 답이 확인된 길).
        /// 에이전트 하나를 계속 쓴다. 대화 기록은 남기지 않는다(addToHistory = false).
        /// </summary>
        private static int Serve(LLMService llm, long loadMs)
        {
            using StreamReader reader = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            using StreamWriter writer = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { NewLine = "\n", AutoFlush = true };
            LLMAgent agent = new LLMAgent(llm, "");
            writer.WriteLine(ReplyMark + new JObject { { "ready", true }, { "loadMs", loadMs }, { "cachePrompt", CachePrompt }, { "ansiCodePage", GetACP() } }.ToString(Formatting.None));
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                JObject reply = new JObject();
                try
                {
                    JObject request = JObject.Parse(line);
                    if ((bool?)request["quit"] == true)
                    {
                        break;
                    }

                    reply["id"] = request["id"];
                    agent.SystemPrompt = (string)request["system"];
                    agent.SetCompletionParameters(new JObject
                    {
                        { "temperature", request["temperature"] },
                        { "seed", request["seed"] },
                        { "n_predict", request["n_predict"] },
                        { "cache_prompt", CachePrompt },
                    });
                    agent.SetGrammar(request["schema"].ToString(Formatting.None));
                    Stopwatch watch = Stopwatch.StartNew();
                    string raw = agent.Chat((string)request["user"], false, null, true);
                    long ms = watch.ElapsedMilliseconds;
                    JObject json = JObject.Parse(raw);
                    reply["ok"] = true;
                    reply["content"] = json["content"];
                    reply["ms"] = ms;
                    reply["tokensEvaluated"] = json["tokens_evaluated"];
                    reply["tokensPredicted"] = json["tokens_predicted"];
                    reply["tokensCached"] = json["tokens_cached"];
                    reply["stop"] = json["stop_type"];
                    reply["promptMs"] = json["timings"]?["prompt_ms"];
                    reply["predictedMs"] = json["timings"]?["predicted_ms"];
                }
                catch (Exception e)
                {
                    reply["ok"] = false;
                    reply["error"] = e.GetType().Name + ": " + e.Message;
                }

                writer.WriteLine(ReplyMark + reply.ToString(Formatting.None));
            }

            return 0;
        }

        /// <summary>요청 하나를 여러 번 물어 답 전체(JSON)와 시간 내역을 본다.</summary>
        private static int One(LLMService llm, string file, int times)
        {
            JObject body = JObject.Parse(File.ReadAllText(file, Encoding.UTF8));
            JArray messages = (JArray)body["messages"];
            JObject options = (JObject)body["options"];
            for (int i = 0; i < times; i++)
            {
                // 설정과 문법은 서비스가 아니라 에이전트에 걸어야 적용된다(서비스에 걸면 기본값으로 돈다: 12-04 확인).
                LLMAgent agent = new LLMAgent(llm, (string)messages[0]["content"]);
                agent.SetCompletionParameters(new JObject
                {
                    { "temperature", options["temperature"] },
                    { "seed", options["seed"] },
                    { "n_predict", options["num_predict"] },
                    { "cache_prompt", CachePrompt },
                });
                agent.SetGrammar(body["format"].ToString(Formatting.None));
                Stopwatch watch = Stopwatch.StartNew();
                string raw = agent.Chat((string)messages[1]["content"], false, null, true);
                long ms = watch.ElapsedMilliseconds;
                JObject json = JObject.Parse(raw);
                string prompt = (string)json["prompt"] ?? "";
                Console.WriteLine($"---- {i + 1}번째: {ms} ms, 키 {string.Join(",", json.Properties().Select(x => x.Name))}");
                Console.WriteLine($"content: {json["content"]}");
                Console.WriteLine($"timings: {json["timings"]?.ToString(Formatting.None)}");
                Console.WriteLine($"tokens_cached: {json["tokens_cached"]} tokens_evaluated: {json["tokens_evaluated"]} tokens_predicted: {json["tokens_predicted"]} stop: {json["stop_type"]}");
                if (i == 0)
                {
                    Console.WriteLine($"prompt 길이 {prompt.Length}, 끝 160자: {prompt.Substring(Math.Max(0, prompt.Length - 160))}");
                    JObject settings = json["generation_settings"] as JObject;
                    if (settings != null)
                    {
                        foreach (string key in new[] { "temperature", "seed", "n_predict", "top_k", "top_p", "min_p", "repeat_penalty", "samplers", "chat_format", "reasoning_format" })
                        {
                            Console.WriteLine($"  설정 {key}: {settings[key]?.ToString(Formatting.None)}");
                        }

                        string grammar = (string)settings["grammar"] ?? "";
                        string head = grammar.Substring(0, Math.Min(260, grammar.Length)).Replace('\n', '|');
                        Console.WriteLine($"  설정 grammar 길이 {grammar.Length}: {head}");
                    }
                }
            }

            return 0;
        }

        private static int Replay(LLMService llm, string requestDir, string outPath, string route, int repeat)
        {
            string[] files = Directory.GetFiles(requestDir, "*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
            using StreamWriter writer = new StreamWriter(outPath, false, new UTF8Encoding(false)) { NewLine = "\n" };
            bool shown = false;
            for (int round = 0; round < repeat; round++)
            {
                foreach (string file in files)
                {
                    JObject body = JObject.Parse(File.ReadAllText(file, Encoding.UTF8));
                    JArray messages = (JArray)body["messages"];
                    string system = (string)messages[0]["content"];
                    string user = (string)messages[1]["content"];
                    JObject options = (JObject)body["options"];
                    llm.SetCompletionParameters(new JObject
                    {
                        { "temperature", options["temperature"] },
                        { "seed", options["seed"] },
                        { "n_predict", options["num_predict"] },
                    });
                    llm.SetGrammar(body["format"].ToString(Formatting.None));

                    string prompt = null;
                    string response;
                    Stopwatch watch = Stopwatch.StartNew();
                    if (route == "agent")
                    {
                        LLMAgent agent = new LLMAgent(llm, system);
                        agent.SetCompletionParameters(new JObject
                        {
                            { "temperature", options["temperature"] },
                            { "seed", options["seed"] },
                            { "n_predict", options["num_predict"] },
                            { "cache_prompt", CachePrompt },
                        });
                        JObject schema = (JObject)body["format"].DeepClone();
                        if (Environment.GetEnvironmentVariable("LLM_PROBE_NO_REASON") == "1")
                        {
                            // 이유 문장을 형식에서 뺀다(점수와 선택만). 이유는 선택 뒤에 나오므로 앞부분의 답은 같아야 한다.
                            ((JObject)schema["properties"]).Remove("reason");
                            schema["required"] = new JArray("scores", "choice");
                        }

                        agent.SetGrammar(schema.ToString(Formatting.None));
                        response = agent.Chat(user, false);
                    }
                    else
                    {
                        prompt = llm.ApplyTemplate(messages);
                        if (route == "nothink")
                        {
                            prompt += EmptyThink;
                        }

                        response = llm.Completion(prompt);
                    }

                    long ms = watch.ElapsedMilliseconds;
                    if (!shown)
                    {
                        shown = true;
                        string template = prompt ?? llm.ApplyTemplate(messages);
                        Console.WriteLine("---- 틀을 입힌 프롬프트의 앞 300자와 끝 200자 ----");
                        Console.WriteLine(template.Substring(0, Math.Min(300, template.Length)));
                        Console.WriteLine("....");
                        Console.WriteLine(template.Substring(Math.Max(0, template.Length - 200)));
                        Console.WriteLine("---- 첫 답 ----");
                        Console.WriteLine(response);
                    }

                    writer.WriteLine(new JObject
                    {
                        { "file", Path.GetFileName(file) }, { "route", route }, { "round", round },
                        { "ms", ms }, { "response", response },
                    }.ToString(Formatting.None));
                    writer.Flush();
                }
            }

            Console.WriteLine($"요청 {files.Length * repeat}개 → {outPath}");
            return 0;
        }
    }
}
