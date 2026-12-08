using System.IO;
using System.Linq;

class P {
    static void Main() {
        var lines = File.ReadAllLines(@""d:\ProjectLearn3D\arrow_plus\Assets\GeckoArrow\Scripts\Runtime\GameplaySystem\AutoLevelSolver.cs"");
        int count = 0;
        for (int i = 0; i < 465; i++) {
            if (lines[i].Contains(""{ "")) count++;
            if (lines[i].Contains(""}"")) count--;
            if (lines[i].Contains(""{"") && !lines[i].Contains(""} "")) count++;
            if (lines[i].Contains(""blockedByGraph"")) System.Console.WriteLine($""[{i+1}/{count}] {lines[i].Trim()}"");
        }
    }
}
