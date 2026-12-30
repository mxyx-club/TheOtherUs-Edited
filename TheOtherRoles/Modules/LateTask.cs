namespace TheOtherRoles.Modules;

internal class LateTask
{
    public string name;
    public float timer;
    public Action action;
    public static List<LateTask> Tasks = new();
    public bool Run(float deltaTime)
    {
        timer -= deltaTime;
        if (timer <= 0)
        {
            action();
            Info($"New LateTask  \"{name}\"  Is Created", "LateTask");
            return true;
        }
        return false;
    }

    public LateTask(Action action, float time, string name = "No Name Task")
    {
        this.action = action;
        timer = time;
        this.name = name;
        Tasks.Add(this);
    }

    public static void Update(float deltaTime)
    {
        var TasksToRemove = new List<LateTask>();
        for (int i = 0; i < Tasks.Count; i++)
        {
            var task = Tasks[i];
            try
            {
                if (task.Run(deltaTime))
                {
                    TasksToRemove.Add(task);
                }
            }
            catch (Exception e)
            {
                Error(e, "LateTask");
                TasksToRemove.Add(task);
            }
        }
        TasksToRemove.ForEach(task => Tasks.Remove(task));
    }
}

[HarmonyPatch(typeof(ModManager), nameof(ModManager.LateUpdate))]
internal class ModManagerLateUpdatePatch
{
    public static void Prefix(ModManager __instance)
    {
        if (__instance.localCamera != null || Camera.main != null)
            __instance.ShowModStamp();
        LateTask.Update(Time.deltaTime);
    }
}