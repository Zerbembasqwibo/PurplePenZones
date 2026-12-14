using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PurplePen;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePenZones.Tests
{
    /// <summary>
    /// Registers the services that PurplePenCore asks for when it reads an event file.
    /// The test events have no map file, so the services are asked for but never really used:
    /// minimal stand-ins are enough, and the test project needs no graphics library.
    /// </summary>
    [TestClass]
    public class TestServices
    {
        [AssemblyInitialize]
        public static void Initialize(TestContext context)
        {
            if (Services.ServiceProvider == null)
                Services.RegisterServiceProvider(new Provider());
        }

        class Provider : IServiceProvider
        {
            readonly Dictionary<Type, object> services = new Dictionary<Type, object> {
                { typeof(ITextMetrics), new NoTextMetrics() },
                { typeof(IFileLoaderProvider), new NoFileLoaderProvider() },
            };

            public object GetService(Type serviceType)
            {
                services.TryGetValue(serviceType, out object service);
                return service;
            }
        }

        class NoTextMetrics : ITextMetrics
        {
            public ITextFaceMetrics GetTextFaceMetrics(string familyName, float emHeight, TextEffects effects) =>
                throw new NotSupportedException("No fonts in zone tests.");
            public bool TextFaceIsInstalled(string familyName) => false;
            public void Dispose() { }
        }

        class NoFileLoaderProvider : IFileLoaderProvider
        {
            public IFileLoader GetFileLoaderForDirectory(string path) => null;
        }
    }
}
