using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Application.Combat.EnemyPlanner;

namespace ProjectL.Research.PlannerHost
{
    /// <summary>
    /// 연구용 계획 프로그램의 시작 코드(LLMTest/docs/2026-12-03-planner-out-of-process-design.md).
    /// 표준 입력으로 계획 요청을 받고 표준 출력으로 계획을 돌려준다. 진단 글은 표준 오류로 나간다.
    /// 본체는 계획 AI 폴더의 <see cref="PlannerRemoteHost"/>다. 표준 입력이 닫히면(게임이 끝나면) 끝난다.
    /// 인자 <c>--workers N</c>으로 일꾼 수를 정할 수 있다(없으면 이 PC의 논리 코어 수로 정한다).
    /// 인자 <c>--parent 프로세스번호</c>를 주면 그 프로세스(게임)가 끝났는지 1초마다 보고, 끝났으면 스스로 끝난다.
    /// 게임이 강제로 끝날 때 프로세스가 통로를 쥔 채 남는 경우가 있어서(2026-12-04, 설계 §12.2) 통로가 닫히는 것만 믿지 않는다.
    /// 인자 <c>--warm 폴더</c>를 주면 그 폴더의 판 파일(<c>*.bin</c>, 이름순, 최대 <see cref="MaxWarmBoards"/>개)로 뜨자마자 데운다
    /// (설계 §14). 폴더가 없거나 비었으면 데우지 않고 그 사실을 알린다.
    /// 인자 <c>--check-warm 폴더</c>를 주면 계획을 받지 않고, 그 폴더의 판을 읽을 수 있는지만 보고 끝난다(빌드 스크립트용).
    /// 판마다 한 줄을 표준 출력에 적고, 읽지 못한 판 수(판이 하나도 없으면 1)가 종료 값이다.
    /// </summary>
    internal static class Program
    {
        /// <summary>데우는 판 수의 위쪽 끝. 폴더에 파일이 더 있어도 이만큼만 읽는다.</summary>
        private const int MaxWarmBoards = 16;

        private static int Main(string[] args)
        {
            int workers = 0, parent = 0;
            string warm = null, check = null;
            for (int index = 0; index + 1 < args.Length; index++)
            {
                if (args[index] == "--workers") int.TryParse(args[index + 1], out workers);
                if (args[index] == "--parent") int.TryParse(args[index + 1], out parent);
                if (args[index] == "--warm") warm = args[index + 1];
                if (args[index] == "--check-warm") check = args[index + 1];
            }
            if (check != null) return CheckWarm(check);
            try
            {
                // 게임의 메인·렌더 스레드가 먼저 돌게 우선순위를 보통보다 낮게 둔다(설계 OP5).
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
            }
            catch (Exception)
            {
                // 우선순위를 못 바꿔도 계획은 세운다.
            }
            if (parent > 0) new Thread(() => WatchParent(parent)) { IsBackground = true, Name = "planner-host-parent" }.Start();
            using Stream input = Console.OpenStandardInput();
            using Stream output = Console.OpenStandardOutput();
            return PlannerRemoteHost.Run(input, output, Console.Error, workers, warm == null ? null : ReadWarmBoards(warm));
        }

        /// <summary>폴더의 판 파일마다 이 프로그램이 읽을 수 있는지 적는다. 읽지 못한 판 수가 돌려주는 값이다(판이 없으면 1).</summary>
        private static int CheckWarm(string folder)
        {
            if (!Directory.Exists(folder))
            {
                Console.WriteLine("warm folder not found: " + folder);
                return 1;
            }
            string[] files = Directory.GetFiles(folder, "*.bin");
            Array.Sort(files, StringComparer.Ordinal);
            if (files.Length == 0)
            {
                Console.WriteLine("no warm boards in " + folder);
                return 1;
            }
            int problems = 0;
            foreach (string file in files)
            {
                byte[] bytes = File.ReadAllBytes(file);
                string problem = PlannerRemoteHost.WarmBoardProblem(bytes);
                if (problem != null) problems++;
                Console.WriteLine((problem == null ? "ok       " : "PROBLEM  ") + Path.GetFileName(file) + " (" + bytes.Length + " bytes)" +
                                  (problem == null ? "" : ": " + problem));
            }
            Console.WriteLine("warm boards " + files.Length + ", unreadable " + problems);
            return problems;
        }

        /// <summary>데울 판 파일을 읽는다. 폴더가 없거나 읽지 못하면 빈 목록이다(본체가 "데울 판 없음"으로 알린다).</summary>
        private static List<byte[]> ReadWarmBoards(string folder)
        {
            var boards = new List<byte[]>();
            try
            {
                if (!Directory.Exists(folder))
                {
                    Console.Error.WriteLine("warm folder not found: " + folder);
                    return boards;
                }
                string[] files = Directory.GetFiles(folder, "*.bin");
                Array.Sort(files, StringComparer.Ordinal);
                foreach (string file in files)
                {
                    if (boards.Count >= MaxWarmBoards) break;
                    boards.Add(File.ReadAllBytes(file));
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("warm boards not read: " + exception.Message);
            }
            return boards;
        }

        /// <summary>
        /// 부모 프로세스가 끝났는지 1초마다 본다. 끝났거나 찾을 수 없으면 이 프로그램을 끝낸다.
        /// 끝났는지는 종료 값으로 본다(<see cref="Process.HasExited"/>): 강제로 끝난 프로세스가 스레드 하나를 남긴 채 사라지지 않아도
        /// 종료 값은 이미 정해져 있다.
        /// </summary>
        private static void WatchParent(int id)
        {
            try
            {
                using Process process = Process.GetProcessById(id);
                while (true)
                {
                    Thread.Sleep(1000);
                    process.Refresh();
                    if (process.HasExited) break;
                }
            }
            catch (Exception)
            {
                // 부모를 찾을 수 없으면 이미 끝난 것으로 본다.
            }
            Console.Error.WriteLine("parent " + id + " is gone; exiting");
            Environment.Exit(0);
        }
    }
}
