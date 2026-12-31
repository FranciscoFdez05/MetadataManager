namespace MetadataManager.UI
{
    /// <summary>
    /// Encabezado de una categoría de la tabla. Un lector de pantalla anuncia su nombre y si está
    /// contraída, que a la vista solo lo indica la flecha.
    /// </summary>
    internal sealed class CategoryCell : DataGridViewTextBoxCell
    {
        private readonly string _description;

        public CategoryCell(string text, string description, bool collapsed)
        {
            Collapsed = collapsed;
            Value = text;
            _description = description;
        }

        public bool Collapsed { get; }

        protected override AccessibleObject CreateAccessibilityInstance() => new CategoryAccessibleObject(this);

        private sealed class CategoryAccessibleObject : DataGridViewTextBoxCellAccessibleObject
        {
            public CategoryAccessibleObject(CategoryCell owner) : base(owner)
            {
            }

            private string Announcement => (Owner as CategoryCell)?._description ?? string.Empty;

            public override string Name => Announcement;

            public override string? Value
            {
                get => Announcement;
                set { }
            }
        }
    }
}
