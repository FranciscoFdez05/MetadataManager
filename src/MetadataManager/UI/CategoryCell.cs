namespace MetadataManager.UI
{
    /// <summary>
    /// Encabezado de una categoría de la tabla. Un lector de pantalla anuncia su nombre y si está
    /// contraída, en lugar de leer el triángulo que lo indica a la vista.
    /// </summary>
    internal sealed class CategoryCell : DataGridViewTextBoxCell
    {
        private readonly string _description;

        public CategoryCell(string text, string description)
        {
            Value = text;
            _description = description;
        }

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
