using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VirtoCommerce.Platform.Core.Settings;
using VirtoCommerce.SqlQueries.Core;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests.Fakes;

internal sealed class FakeSettingsManager(int? commandTimeout) : ISettingsManager
{
    public Task<ObjectSettingEntry> GetObjectSettingAsync(string name, string objectType = null, string objectId = null)
    {
        var descriptor = ModuleConstants.Settings.General.CommandTimeout;
        Assert.Equal(descriptor.Name, name);

        return Task.FromResult(new ObjectSettingEntry(descriptor) { Value = commandTimeout });
    }

    public async Task<IEnumerable<ObjectSettingEntry>> GetObjectSettingsAsync(IEnumerable<string> names, string objectType = null, string objectId = null)
    {
        var result = new List<ObjectSettingEntry>();
        foreach (var name in names)
        {
            result.Add(await GetObjectSettingAsync(name, objectType, objectId));
        }

        return result;
    }

    public Task SaveObjectSettingsAsync(IEnumerable<ObjectSettingEntry> objectSettings) => throw new NotSupportedException();
    public Task RemoveObjectSettingsAsync(IEnumerable<ObjectSettingEntry> objectSettings) => throw new NotSupportedException();
    public IEnumerable<SettingDescriptor> AllRegisteredSettings => ModuleConstants.Settings.AllSettings;
    public void RegisterSettings(IEnumerable<SettingDescriptor> settings, string moduleId = null) => throw new NotSupportedException();
    public void RegisterSettingsForType(IEnumerable<SettingDescriptor> settings, string typeName) => throw new NotSupportedException();
    public IEnumerable<SettingDescriptor> GetSettingsForType(string typeName) => throw new NotSupportedException();
    public IDictionary<string, string[]> GetSettingTypeAssignments() => throw new NotSupportedException();
}
