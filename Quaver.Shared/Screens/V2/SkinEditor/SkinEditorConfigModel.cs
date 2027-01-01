using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Quaver.Shared.Skinning.V2;
using Wobble.Configuration;
using Wobble.Graphics.UI.Navigation;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Quaver.Shared.Screens.V2.SkinEditor
{
    internal sealed class SkinEditorProperty
    {
        private static readonly Regex WordBoundary =
            new Regex("(?<!^)([A-Z])", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly PropertyInfo[] chain;
        private readonly object? instanceRoot;
        private readonly object? defaultInstance;

        public string Path { get; }

        public string Name { get; }

        public Type ValueType => chain[chain.Length - 1].PropertyType;

        public bool IsAssetPath => Attribute<SkinAssetPathAttribute>() != null;

        public bool IsColor => Attribute<SkinColorAttribute>() != null;

        public bool IsFont => Attribute<SkinFontAttribute>() != null;

        public bool IsGradientStops => Attribute<SkinV2GradientStopsAttribute>() != null;

        public bool IsFill => chain.Length > 1 && chain[^2].PropertyType == typeof(SkinV2FillConfig);

        public string? StyleGroup { get; }

        public bool AllowsImage(SkinV2Config defaults) => GetParent(defaults) is SkinV2FillConfig { AllowImage: true };

        private object GetParent(SkinV2Config root)
        {
            object current = instanceRoot ?? root;
            for (var i = 0; i < chain.Length - 1; i++)
                current = chain[i].GetValue(current)!;
            
            return current;
        }

        public string FillName => chain[chain.Length - 2].GetCustomAttribute<DisplayAttribute>()?.GetName() ??
            WordBoundary.Replace(chain[chain.Length - 2].Name, " $1");

        public RangeAttribute Range => Attribute<RangeAttribute>();

        public IReadOnlyList<ValidationAttribute> Validators { get; }

        internal SkinEditorProperty(string path, IReadOnlyList<PropertyInfo> properties,
            object? instanceRoot = null, object? defaultInstance = null)
        {
            Path = path;
            chain = properties.ToArray();
            this.instanceRoot = instanceRoot;
            this.defaultInstance = defaultInstance;
            var group = Array.FindIndex(chain, p => p.PropertyType == typeof(SkinV2ImageStyle) ||
                p.PropertyType == typeof(SkinV2BackgroundImageConfig) || p.PropertyType == typeof(SkinV2BackgroundGradientConfig));
            if (group >= 0)
                StyleGroup = string.Join(".", path.Split('.').Take(group + 1));
            else if (IsFill && IsAssetPath)
                StyleGroup = path[..path.LastIndexOf('.')] + ".ImageStyle";
            Name = chain[chain.Length - 1].GetCustomAttribute<DisplayAttribute>()?.GetName() ?? WordBoundary.Replace(chain[chain.Length - 1].Name, " $1");
            Validators = chain[chain.Length - 1].GetCustomAttributes<ValidationAttribute>(true).ToArray();
        }

        public T Attribute<T>() where T : Attribute =>
            chain[chain.Length - 1].GetCustomAttribute<T>(true)!;

        public bool IsVisible(SkinV2Config root)
        {
            if (IsFill)
                return IsColor || IsAssetPath && GetParent(root) is SkinV2FillConfig { AllowImage: true, Mode: NavigationBarBackgroundType.Image };

            object current = instanceRoot ?? root;
            foreach (var property in chain)
            {
                var condition = property.GetCustomAttribute<SkinVisibleWhenAttribute>();
                if (condition != null && !Equals(property.DeclaringType!.GetProperty(condition.Property)?.GetValue(current), condition.Value))
                    return false;
                current = property.GetValue(current)!;
            }

            return true;
        }

        public object GetValue(SkinV2Config root)
        {
            object current = instanceRoot ?? root;
            foreach (var property in chain)
            {
                if (current == null)
                    return null!;
                current = property.GetValue(current)!;
            }

            return current;
        }

        public object GetDefaultValue(SkinV2Config defaults)
        {
            object current = defaultInstance ?? defaults;
            foreach (var property in chain)
            {
                if (current == null)
                    return null!;
                current = property.GetValue(current)!;
            }

            return current;
        }

        public bool TrySetText(SkinV2Config root, string text, out string error)
        {
            if (!TryConvert(text, out var converted, out error))
                return false;

            return TrySetValue(root, converted, out error);
        }

        public bool TrySetValue(SkinV2Config root, object value, out string error)
        {
            object parent = instanceRoot ?? root;
            for (var i = 0; i < chain.Length - 1; i++)
            {
                parent = chain[i].GetValue(parent)!;
                if (parent == null)
                {
                    error = "The containing configuration value is missing.";
                    return false;
                }
            }

            var property = chain[chain.Length - 1];
            var results = new List<ValidationResult>();
            var context = new ValidationContext(parent) { MemberName = property.Name };
            if (!Validator.TryValidateValue(value, context, results, Validators))
            {
                error = string.Join("; ", results.Select(x => x.ErrorMessage));
                return false;
            }

            property.SetValue(parent, value);
            error = null!;
            return true;
        }

        private bool TryConvert(string text, out object value, out string error)
        {
            var type = Nullable.GetUnderlyingType(ValueType) ?? ValueType;
            try
            {
                if (type == typeof(string))
                    value = text ?? string.Empty;
                else if (type == typeof(bool))
                    value = bool.Parse(text);
                else if (type.IsEnum)
                    value = Enum.Parse(type, text, true);
                else if (type == typeof(int))
                    value = int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                else if (type == typeof(float))
                    value = float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                else if (type == typeof(double))
                    value = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
                else if (type == typeof(long))
                    value = long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
                else
                {
                    value = null!;
                    error = $"Values of type {type.Name} require a specialized editor.";
                    return false;
                }
            }
            catch (Exception)
            {
                value = null!;
                error = $"'{text}' is not a valid {Name.ToLowerInvariant()} value.";
                return false;
            }

            error = null!;
            return true;
        }
    }

    internal static class SkinEditorConfigDescriptor
    {
        public static IReadOnlyList<SkinEditorProperty> Discover()
        {
            var result = new List<SkinEditorProperty>();
            Walk(typeof(SkinV2Config), string.Empty, false, new List<PropertyInfo>(), result, null, null);
            return result;
        }

        public static IReadOnlyList<SkinEditorProperty> DiscoverForInstance(object instance, string prefix)
        {
            if (instance == null)
                return Array.Empty<SkinEditorProperty>();

            var result = new List<SkinEditorProperty>();
            var type = instance.GetType();
            var defaultInstance = Activator.CreateInstance(type);
            Walk(type, prefix ?? string.Empty, true, new List<PropertyInfo>(), result, instance, defaultInstance);
            return result;
        }

        private static void Walk(Type type, string parentPath, bool parentEditable,
            List<PropertyInfo> chain, ICollection<SkinEditorProperty> result,
            object? instanceRoot, object? defaultInstance)
        {
            foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.GetMethod == null || property.SetMethod == null ||
                    property.GetIndexParameters().Length != 0 ||
                    property.GetCustomAttribute<YamlIgnoreAttribute>() != null ||
                    property.GetCustomAttribute<SkinEditorIgnoreAttribute>() != null)
                    continue;

                var name = property.GetCustomAttribute<YamlMemberAttribute>()?.Alias;
                if (string.IsNullOrWhiteSpace(name))
                    name = property.Name;

                var path = string.IsNullOrEmpty(parentPath) ? name : parentPath + "." + name;
                var explicitlyEditable = property.GetCustomAttribute<ConfigEditableAttribute>() != null;
                var editable = parentEditable || explicitlyEditable;
                chain.Add(property);

                if (IsNested(property.PropertyType))
                    Walk(property.PropertyType, path, editable, chain, result, instanceRoot, defaultInstance);
                else if (editable)
                    result.Add(new SkinEditorProperty(path, chain, instanceRoot, defaultInstance));

                chain.RemoveAt(chain.Count - 1);
            }
        }

        private static bool IsNested(Type type) =>
            type.IsClass && type != typeof(string) && !typeof(IEnumerable).IsAssignableFrom(type);
    }

    internal sealed class SkinEditorSession
    {
        private static readonly ISerializer Serializer = new SerializerBuilder()
            .WithNamingConvention(new PascalCaseNamingConvention())
            .EmitDefaults()
            .Build();

        private readonly Dictionary<string, IReadOnlyList<SkinEditorProperty>> propertiesByPath = new();
        private string initialSerialized;
        private bool workingDirty;

        public SkinV2Config Initial { get; private set; }

        public SkinV2Config Working { get; private set; }

        public SkinV2Config Defaults { get; } = new SkinV2Config();

        public IReadOnlyList<SkinEditorProperty> Properties { get; } = SkinEditorConfigDescriptor.Discover();

        public SkinEditorProperty FocusedAssetProperty { get; set; } = null!;

        public bool HasInvalidInput { get; set; }

        public string StagedWorkshopPreviewPath { get; set; } = null!;

        public bool HasStagedWorkshopPreview =>
            !string.IsNullOrWhiteSpace(StagedWorkshopPreviewPath);

        public bool IsDirty => HasStagedWorkshopPreview || workingDirty;

        public SkinEditorSession(SkinStoreV2 store)
        {
            Initial = store.CreateEditableSnapshot();
            Working = store.CreateEditableSnapshot();
            initialSerialized = Serializer.Serialize(Initial);
        }

        public IReadOnlyList<SkinEditorProperty> GetProperties(string componentPath)
        {
            if (!propertiesByPath.TryGetValue(componentPath, out var properties))
            {
                properties = Properties.Where(x => x.Path == componentPath || x.Path.StartsWith(componentPath + ".", StringComparison.Ordinal)).ToArray();
                propertiesByPath.Add(componentPath, properties);
            }

            return properties;
        }

        public SkinV2PlacementConfig GetPlacement(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null!;

            object current = Working;
            foreach (var segment in path.Split('.'))
            {
                if (current == null)
                    return null!;

                var property = current.GetType().GetProperty(segment,
                    BindingFlags.Instance | BindingFlags.Public);
                if (property == null)
                    return null!;

                current = property.GetValue(current)!;
            }

            return (current as SkinV2PlacementConfig)!;
        }

        public void RefreshDirtyState() =>
            workingDirty = initialSerialized != Serializer.Serialize(Working);

        public void RestoreInitial()
        {
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(new PascalCaseNamingConvention())
                .Build();
            Working = deserializer.Deserialize<SkinV2Config>(initialSerialized);
            FocusedAssetProperty = null!;
            StagedWorkshopPreviewPath = null!;
            HasInvalidInput = false;
            workingDirty = false;
        }

        public void AcceptWorkingAsBaseline()
        {
            initialSerialized = Serializer.Serialize(Working);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(new PascalCaseNamingConvention())
                .Build();
            Initial = deserializer.Deserialize<SkinV2Config>(initialSerialized);
            StagedWorkshopPreviewPath = null!;
            workingDirty = false;
        }
    }
}
