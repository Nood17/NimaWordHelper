namespace NimaHelper
{
    public sealed class RecipeQueryRow
    {
        public string FirstId { get; }
        public string SecondId { get; }
        public string FirstName { get; }
        public string SecondName { get; }
        public string FirstStatus { get; }
        public string SecondStatus { get; }

        internal RecipeQueryRow(ProgressState state, string first, string second)
        {
            FirstId = first;
            SecondId = second;
            FirstName = DisplayName(state.Database, first);
            SecondName = DisplayName(state.Database, second);
            FirstStatus = Status(state, first);
            SecondStatus = Status(state, second);
        }

        internal static string DisplayName(GameDatabase db, string word)
        {
            string name = db.Label(word);
            return name == word ? word : name + " / " + word;
        }

        private static string Status(ProgressState state, string word)
        {
            if (!state.HasInventory) return "未知";
            return state.Owned.Contains(word) ? "已拥有" : "未拥有";
        }
    }
}
