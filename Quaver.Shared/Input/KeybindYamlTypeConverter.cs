using System;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;

namespace Quaver.Shared.Input
{
    internal sealed class KeybindYamlTypeConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type) => type == typeof(Keybind);

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            if (!parser.Accept<Scalar>(out var scalar)) return Keybind.None;

            var result = new Keybind(scalar.Value);
            parser.MoveNext();

            return result;
        }

        public void WriteYaml(IEmitter emitter, object? value, Type type, ObjectSerializer serializer) =>
            emitter.Emit(new Scalar(TagName.Empty, (value as Keybind ?? Keybind.None).ToString()));
    }
}