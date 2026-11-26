using System;

namespace ZombieSurvival
{
    public static class Program
    {
        [STAThread]
        static void Main()
        {
            using (var game = new ZombieGame())
                game.Run();
        }
    }
}
