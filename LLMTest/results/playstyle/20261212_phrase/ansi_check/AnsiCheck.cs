// Unity에 든 Mono 실행기가 Marshal.PtrToStringAnsi · StringToHGlobalAnsi를 어떤 글자 부호로 다루는지 본다.
// LlamaLib 본체는 UTF-8 글을 돌려준다. 그 바이트를 그대로 만들어 PtrToStringAnsi로 읽어 본다.
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class AnsiCheck
{
    public static int Main()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        string[] samples =
        {
            "{\"content\":\"{\\\"outline\\\": \\\"reduce the 攻\\\", \\\"plan\\\": [\\\"assault\\\"]}\"}",
            "{\"content\":\"{\\\"outline\\\": \\\"for a 反击\\\", \\\"plan\\\": [\\\"lure\\\"]}\"}",
            "한국어 문장",
        };
        Console.WriteLine("runtime: " + (Type.GetType("Mono.Runtime") != null ? "Mono" : ".NET") + " " + Environment.Version);
        Console.WriteLine("Encoding.Default: " + Encoding.Default.WebName + " (" + Encoding.Default.CodePage + ")");
        foreach (string sample in samples)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(sample);
            IntPtr ptr = Marshal.AllocHGlobal(utf8.Length + 1);
            Marshal.Copy(utf8, 0, ptr, utf8.Length);
            Marshal.WriteByte(ptr, utf8.Length, 0);
            string read = Marshal.PtrToStringAnsi(ptr);
            Marshal.FreeHGlobal(ptr);
            Console.WriteLine("PtrToStringAnsi 같음: " + (read == sample) + " | " + read);

            IntPtr back = Marshal.StringToHGlobalAnsi(sample);
            int length = 0;
            while (Marshal.ReadByte(back, length) != 0)
            {
                length++;
            }

            byte[] sent = new byte[length];
            Marshal.Copy(back, sent, 0, length);
            Marshal.FreeHGlobal(back);
            bool sameBytes = sent.Length == utf8.Length;
            for (int i = 0; sameBytes && i < sent.Length; i++)
            {
                sameBytes = sent[i] == utf8[i];
            }

            Console.WriteLine("StringToHGlobalAnsi가 UTF-8 바이트와 같음: " + sameBytes + " (" + sent.Length + " 바이트, UTF-8은 " + utf8.Length + ")");
        }

        return 0;
    }
}
