namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class PropertyItemViewModel(string name, string value, bool isSection = false, PropertyItemLayout layout = PropertyItemLayout.Standard) : BindableBase
    {
        private string _value = value;

        public bool IsSection { get; } = isSection;
        public PropertyItemLayout Layout { get; } = layout;
        public string Name { get; } = name;

        public string Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }
    }
}
