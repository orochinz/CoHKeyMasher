using System;
using System.Reflection;
using System.Runtime.Serialization;
using BenchmarkDotNet.Attributes;
using System.Windows.Forms;

namespace CoHKeyMasher.Benchmarks
{
    [MemoryDiagnoser]
    public class PostKeyBenchmark
    {
        private object formInstance;
        private MethodInfo postKeyMethod;
        private IntPtr fakeHwnd = (IntPtr)0x12345;

        [GlobalSetup]
        public void Setup()
        {
            var formType = typeof(CoHKeyMasher.Form1);
            formInstance = FormatterServices.GetUninitializedObject(formType);
            postKeyMethod = formType.GetMethod("PostKeyToWindow", BindingFlags.NonPublic | BindingFlags.Instance);
            if (postKeyMethod == null)
                throw new InvalidOperationException("Could not find PostKeyToWindow method via reflection.");
        }

        [Benchmark]
        public void InvokePostKeyToWindow()
        {
            postKeyMethod.Invoke(formInstance, new object[] { fakeHwnd, Keys.D1 });
        }
    }
}