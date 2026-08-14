targetScope = 'resourceGroup'

@description('Short globally unique product prefix.')
param appName string = 'civilsiteintel'
param location string = resourceGroup().location
param environmentName string = 'beta'
param apiImage string
param workerImage string
param pdfRendererImage string
@description('Stable HTTPS origin for the PWA, without a trailing slash.')
param publicWebOrigin string
param postgresAdminLogin string
@secure()
param postgresAdminPassword string
param entraAuthority string = ''
param entraAudience string = ''
param azureMapsClientId string = ''
@secure()
param stripeSecretKey string
@secure()
param stripeWebhookSecret string
param stripeProPriceId string
@secure()
param airNowApiKey string
@secure()
param nrelApiKey string
@description('NWS-compliant product/contact User-Agent, for example CivilSiteIntelligence/1.0 (+https://app.example/support).')
param nwsUserAgent string
@description('Optional Azure Container Registry name in this resource group. When supplied, managed identities receive AcrPull.')
param containerRegistryName string = ''

var resourcePrefix = '${appName}-${environmentName}'
var tags = { product: 'Civil Site Intelligence', environment: environmentName }

resource apiIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${resourcePrefix}-api-id'
  location: location
  tags: tags
}

resource workerIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${resourcePrefix}-worker-id'
  location: location
  tags: tags
}

resource pdfIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2023-01-31' = {
  name: '${resourcePrefix}-pdf-id'
  location: location
  tags: tags
}

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2023-07-01' existing = if (!empty(containerRegistryName)) {
  name: empty(containerRegistryName) ? 'notconfigured' : containerRegistryName
}

resource logs 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: '${resourcePrefix}-logs'
  location: location
  tags: tags
  properties: { retentionInDays: 30, features: { enableLogAccessUsingOnlyResourcePermissions: true } }
}

resource insights 'Microsoft.Insights/components@2020-02-02' = {
  name: '${resourcePrefix}-insights'
  location: location
  kind: 'web'
  tags: tags
  properties: { Application_Type: 'web', WorkspaceResourceId: logs.id }
}

resource storage 'Microsoft.Storage/storageAccounts@2023-05-01' = {
  #disable-next-line BCP334
  name: take(replace('${appName}${environmentName}${uniqueString(resourceGroup().id)}', '-', ''), 24)
  location: location
  tags: tags
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: { allowBlobPublicAccess: false, minimumTlsVersion: 'TLS1_2', supportsHttpsTrafficOnly: true }
}

resource reports 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  name: '${storage.name}/default/reports'
  properties: { publicAccess: 'None' }
}

resource serviceBus 'Microsoft.ServiceBus/namespaces@2024-01-01' = {
  name: '${resourcePrefix}-bus'
  location: location
  tags: tags
  sku: { name: 'Standard', tier: 'Standard' }
  properties: { minimumTlsVersion: '1.2', publicNetworkAccess: 'Enabled', disableLocalAuth: true }
}

resource reportQueue 'Microsoft.ServiceBus/namespaces/queues@2024-01-01' = {
  parent: serviceBus
  name: 'report-jobs'
  properties: {
    lockDuration: 'PT5M'
    maxDeliveryCount: 5
    deadLetteringOnMessageExpiration: true
    requiresDuplicateDetection: true
    duplicateDetectionHistoryTimeWindow: 'PT10M'
  }
}

resource keyVault 'Microsoft.KeyVault/vaults@2023-07-01' = {
  name: '${resourcePrefix}-kv'
  location: location
  tags: tags
  properties: {
    tenantId: subscription().tenantId
    sku: { family: 'A', name: 'standard' }
    enableRbacAuthorization: true
    enableSoftDelete: true
    softDeleteRetentionInDays: 30
    publicNetworkAccess: 'Enabled'
  }
}

resource stripeKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'stripe-secret-key'
  properties: { value: stripeSecretKey }
}

resource stripeWebhookKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'stripe-webhook-secret'
  properties: { value: stripeWebhookSecret }
}

resource airNowKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'airnow-api-key'
  properties: { value: airNowApiKey }
}

resource nrelKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'nrel-api-key'
  properties: { value: nrelApiKey }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${resourcePrefix}-pg'
  location: location
  tags: tags
  sku: { name: 'Standard_B1ms', tier: 'Burstable' }
  properties: {
    version: '17'
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: postgresAdminPassword
    storage: { storageSizeGB: 32 }
    backup: { backupRetentionDays: 7, geoRedundantBackup: 'Disabled' }
    highAvailability: { mode: 'Disabled' }
  }
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: 'civilsite'
  properties: { charset: 'UTF8', collation: 'en_US.utf8' }
}

var postgresConnectionString = 'Host=${postgres.properties.fullyQualifiedDomainName};Port=5432;Database=${database.name};Username=${postgresAdminLogin};Password=${postgresAdminPassword};SSL Mode=Require;Trust Server Certificate=false'

resource pgExtensions 'Microsoft.DBforPostgreSQL/flexibleServers/configurations@2024-08-01' = {
  parent: postgres
  name: 'azure.extensions'
  properties: { value: 'POSTGIS', source: 'user-override' }
}

resource allowAzureServices 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2024-08-01' = {
  parent: postgres
  name: 'AllowAzureServices'
  properties: { startIpAddress: '0.0.0.0', endIpAddress: '0.0.0.0' }
}

resource containerEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${resourcePrefix}-cae'
  location: location
  tags: tags
  properties: { appLogsConfiguration: { destination: 'log-analytics', logAnalyticsConfiguration: { customerId: logs.properties.customerId, sharedKey: logs.listKeys().primarySharedKey } } }
}

resource pdfRenderer 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-pdf'
  location: location
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${pdfIdentity.id}': {} } }
  properties: {
    managedEnvironmentId: containerEnvironment.id
    configuration: {
      ingress: { external: false, targetPort: 3000, transport: 'http', allowInsecure: false }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: pdfIdentity.id }]
    }
    template: {
      containers: [{
        name: 'pdf-renderer'
        image: pdfRendererImage
        env: [
          { name: 'PORT', value: '3000' }
          { name: 'MAX_CONCURRENT_PAGES', value: '4' }
        ]
        resources: { cpu: json('1.0'), memory: '2Gi' }
      }]
      scale: { minReplicas: 1, maxReplicas: 2 }
    }
  }
  dependsOn: empty(containerRegistryName) ? [] : [pdfAcrPull]
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-api'
  location: location
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${apiIdentity.id}': {} } }
  properties: {
    managedEnvironmentId: containerEnvironment.id
    configuration: {
      ingress: { external: true, targetPort: 8080, transport: 'auto', allowInsecure: false }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: apiIdentity.id }]
      secrets: [
        { name: 'postgres-connection', value: postgresConnectionString }
        { name: 'stripe-secret-key', keyVaultUrl: stripeKeySecret.properties.secretUriWithVersion, identity: apiIdentity.id }
        { name: 'stripe-webhook-secret', keyVaultUrl: stripeWebhookKeySecret.properties.secretUriWithVersion, identity: apiIdentity.id }
        { name: 'airnow-api-key', keyVaultUrl: airNowKeySecret.properties.secretUriWithVersion, identity: apiIdentity.id }
        { name: 'nrel-api-key', keyVaultUrl: nrelKeySecret.properties.secretUriWithVersion, identity: apiIdentity.id }
      ]
    }
    template: {
      containers: [{
        name: 'api'
        image: apiImage
        env: [
          { name: 'ASPNETCORE_URLS', value: 'http://+:8080' }
          { name: 'AZURE_CLIENT_ID', value: apiIdentity.properties.clientId }
          { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }
          { name: 'Authentication__Authority', value: entraAuthority }
          { name: 'Authentication__Audience', value: entraAudience }
          { name: 'App__PublicUrl', value: publicWebOrigin }
          { name: 'AzureMaps__ClientId', value: azureMapsClientId }
          { name: 'Storage__ServiceUri', value: storage.properties.primaryEndpoints.blob }
          { name: 'Storage__Container', value: 'reports' }
          { name: 'ServiceBus__FullyQualifiedNamespace', value: '${serviceBus.name}.servicebus.windows.net' }
          { name: 'ServiceBus__QueueName', value: reportQueue.name }
          { name: 'PdfRenderer__BaseUrl', value: 'https://${pdfRenderer.properties.configuration.ingress.fqdn}' }
          { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
          { name: 'OTEL_SERVICE_NAME', value: 'civil-site-api' }
          { name: 'Worker__RunInApi', value: 'false' }
          { name: 'Stripe__SecretKey', secretRef: 'stripe-secret-key' }
          { name: 'Stripe__WebhookSecret', secretRef: 'stripe-webhook-secret' }
          { name: 'Stripe__ProPriceId', value: stripeProPriceId }
          { name: 'Providers__NwsUserAgent', value: nwsUserAgent }
          { name: 'Providers__AirNowApiKey', secretRef: 'airnow-api-key' }
          { name: 'Providers__NrelApiKey', secretRef: 'nrel-api-key' }
        ]
        resources: { cpu: json('0.5'), memory: '1Gi' }
      }]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
  dependsOn: [apiKeyVaultAccess, apiAcrPull]
}

resource worker 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-worker'
  location: location
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    managedEnvironmentId: containerEnvironment.id
    configuration: {
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: [
        { name: 'postgres-connection', value: postgresConnectionString }
        { name: 'airnow-api-key', keyVaultUrl: airNowKeySecret.properties.secretUriWithVersion, identity: workerIdentity.id }
        { name: 'nrel-api-key', keyVaultUrl: nrelKeySecret.properties.secretUriWithVersion, identity: workerIdentity.id }
      ]
    }
    template: {
      containers: [{ name: 'worker', image: workerImage, env: [{ name: 'AZURE_CLIENT_ID', value: workerIdentity.properties.clientId }, { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }, { name: 'ServiceBus__FullyQualifiedNamespace', value: '${serviceBus.name}.servicebus.windows.net' }, { name: 'ServiceBus__QueueName', value: reportQueue.name }, { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }, { name: 'OTEL_SERVICE_NAME', value: 'civil-site-worker' }, { name: 'Providers__NwsUserAgent', value: nwsUserAgent }, { name: 'Providers__AirNowApiKey', secretRef: 'airnow-api-key' }, { name: 'Providers__NrelApiKey', secretRef: 'nrel-api-key' }], resources: { cpu: json('0.5'), memory: '1Gi' } }]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
  dependsOn: [workerKeyVaultAccess, workerAcrPull]
}

var blobDataContributorRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', 'ba92f5b4-2d11-453d-a403-e96b0029c9fe')
var serviceBusSenderRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '69a216fc-b8fb-44d8-bc22-1f3c2cd27a39')
var serviceBusReceiverRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4f6d3b9b-027b-4f4c-9142-0e5a2a2247e0')
var keyVaultSecretsUserRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '4633458b-17de-408a-b874-0445c86b69e6')
var acrPullRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')

resource apiBlobAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, apiIdentity.id, blobDataContributorRole)
  scope: storage
  properties: { roleDefinitionId: blobDataContributorRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource apiBusSendAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, apiIdentity.id, serviceBusSenderRole)
  scope: serviceBus
  properties: { roleDefinitionId: serviceBusSenderRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource workerBusReceiveAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(serviceBus.id, workerIdentity.id, serviceBusReceiverRole)
  scope: serviceBus
  properties: { roleDefinitionId: serviceBusReceiverRole, principalId: workerIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource apiKeyVaultAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, apiIdentity.id, keyVaultSecretsUserRole)
  scope: keyVault
  properties: { roleDefinitionId: keyVaultSecretsUserRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource workerKeyVaultAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(keyVault.id, workerIdentity.id, keyVaultSecretsUserRole)
  scope: keyVault
  properties: { roleDefinitionId: keyVaultSecretsUserRole, principalId: workerIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource apiAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(containerRegistryName)) {
  name: guid(containerRegistry.id, apiIdentity.id, acrPullRole)
  scope: containerRegistry
  properties: { roleDefinitionId: acrPullRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource workerAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(containerRegistryName)) {
  name: guid(containerRegistry.id, workerIdentity.id, acrPullRole)
  scope: containerRegistry
  properties: { roleDefinitionId: acrPullRole, principalId: workerIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource pdfAcrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = if (!empty(containerRegistryName)) {
  name: guid(containerRegistry.id, pdfIdentity.id, acrPullRole)
  scope: containerRegistry
  properties: { roleDefinitionId: acrPullRole, principalId: pdfIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource web 'Microsoft.Web/staticSites@2023-12-01' = {
  name: '${resourcePrefix}-web'
  location: location
  tags: tags
  sku: { name: 'Standard', tier: 'Standard' }
  properties: { allowConfigFileUpdates: true, enterpriseGradeCdnStatus: 'Disabled', stagingEnvironmentPolicy: 'Enabled' }
}

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
output webHost string = web.properties.defaultHostname
output keyVaultName string = keyVault.name
output serviceBusQueue string = reportQueue.name
output pdfRendererHost string = pdfRenderer.properties.configuration.ingress.fqdn
