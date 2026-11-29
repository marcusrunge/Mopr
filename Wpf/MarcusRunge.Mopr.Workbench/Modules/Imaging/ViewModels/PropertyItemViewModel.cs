using Prism.Mvvm;

namespace MarcusRunge.Mopr.Workbench.Modules.Imaging.ViewModels
{
    public sealed class PropertyItemViewModel(string name, string value, bool isSection = false) : BindableBase
    {
        private string _value = value;

        public bool IsSection { get; } = isSection;
        public string Name { get; } = name;

        public string Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }
    }
}
