internal static class Program
{
    private static int Main(string[] args)
    {
        string[] rest = new string[args.Length - 1];
        System.Array.Copy(args, 1, rest, 0, rest.Length);
        return Hacs.MonoBench.Entry.Main2(args[0], rest);
    }
}
