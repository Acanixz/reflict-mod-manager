namespace reflict_mod_manager.ViewModels
{
    /// <summary>One FAQ entry on the Help screen.</summary>
    public class HelpTopic(string question, string answer)
    {
        public string Question { get; } = question;
        public string Answer { get; } = answer;
    }
}
