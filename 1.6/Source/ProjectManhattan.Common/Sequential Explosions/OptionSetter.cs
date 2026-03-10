using System;

namespace ProjectManhattan
{
    public static class OptionSetter
    {
        public static void SetIfValue<T>(this T? value, Action<T> setter) where T : struct
        {
            if (value.HasValue)
                setter(value.Value);
        }
        public static void SetIfNotNull<T>(this T value, Action<T> setter) where T : class
        {
            if (value != null)
                setter(value);
        }
    }
}
