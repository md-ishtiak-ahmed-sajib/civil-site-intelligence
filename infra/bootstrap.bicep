targetScope = 'resourceGroup'

@description('Globally unique Azure Container Registry name.')
param containerRegistryName string
param location string = 'eastus2'
param environmentName string = 'beta'

resource registry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: containerRegistryName
  location: location
  tags: { product: 'Civil Site Intelligence', environment: environmentName }
  sku: { name: 'Basic' }
  properties: { adminUserEnabled: false, publicNetworkAccess: 'Enabled', dataEndpointEnabled: false }
}

output loginServer string = registry.properties.loginServer
