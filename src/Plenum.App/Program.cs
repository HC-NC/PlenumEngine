using System;

namespace Plenum.App;

public static class Program
{
    public static void Main(string[] args)
    {
        try
        {
            new PlenumApplication().Run(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            Environment.ExitCode = 1;
        }
    }
}
