targetScope = 'resourceGroup'

@description('Short globally unique product prefix.')
param appName string = 'civilsiteintel'
param location string = 'eastus2'
@description('Region for the VNet, PostgreSQL, Container Apps, and Container Apps jobs. Defaults to the shared-resource region.')
param workloadLocation string = location
@allowed(['beta', 'production'])
param environmentName string = 'beta'
param apiImage string
param workerImage string
param pdfRendererImage string
param fdotIngestImage string
param migrationImage string
param nbiIngestImage string
@description('Restricted beta-entitlement administration image. Required only in beta_grants mode.')
param releaseOpsImage string = ''
@allowed(['disabled', 'beta_grants', 'stripe'])
@description('Commerce behavior for this release. Production Store launch uses disabled; private beta uses beta_grants.')
param billingMode string = 'disabled'
@allowed(['Free', 'Standard'])
param staticWebAppSku string = 'Free'
@description('Optional stable HTTPS origin for the PWA, without a trailing slash. Leave empty to use the Azure Static Web Apps generated HTTPS hostname.')
param publicWebOrigin string = ''
param postgresAdminLogin string
@secure()
param postgresAdminPassword string
@description('Versioned Microsoft Entra External ID authority used by the API bearer-token validator.')
param entraApiAuthority string = ''
param entraAudience string = ''
@description('Existing Azure Maps account in this resource group.')
param azureMapsAccountName string = '${appName}-${environmentName}-maps'
@secure()
param stripeSecretKey string = ''
@secure()
param stripeWebhookSecret string = ''
param stripeProPriceId string = ''
@secure()
param airNowApiKey string = ''
@secure()
param nrelApiKey string = ''
@description('Enable permanent owner-only Pro access in the private beta. Never enable this in production.')
param enableBetaDeveloperAccess bool = false
@description('Remove application report and project quotas only for the configured private-beta developer. Requires enableBetaDeveloperAccess.')
param enableBetaDeveloperUnlimitedAccess bool = false
@secure()
@description('Exact verified email claim for the beta developer account.')
param betaDeveloperEmail string = ''
@secure()
@description('Immutable External ID object ID for the beta developer account.')
param betaDeveloperObjectId string = ''
@description('NWS-compliant product/contact User-Agent, for example CivilSiteIntelligence/1.0 (+https://app.example/support).')
param nwsUserAgent string
@description('Optional Azure Container Registry name in this resource group. When supplied, managed identities receive AcrPull.')
param containerRegistryName string = ''
@description('Email receiver for production alerts.')
param alertEmail string = 'ishtiaksajib.duengg@bec.edu.bd'
@description('Create log-query alerts only after Application Insights has ingested the tables referenced by their KQL queries.')
param enableApplicationLogAlerts bool = false
@description('Optional custom PWA hostname such as app.example.com. DNS validation is still required.')
param customWebDomain string = ''
@description('Optional custom API hostname such as api.example.com. Create the required DNS record before deployment.')
param customApiDomain string = ''
@description('Private HTTPS Blob URL for the approved FHWA NBI/SNBI import file.')
param nbiImportBlobUri string = ''
@description('Optional official FHWA ZIP URL. The NBI job downloads only from the allowlisted FHWA HTTPS host and stages the extracted file privately.')
param nbiSourceZipUrl string = ''
@description('Private HTTPS Blob URL used to stage the extracted official FHWA file when nbiSourceZipUrl is supplied.')
param nbiStagingBlobUri string = ''
@description('Approved FHWA dataset year used by the NBI import.')
param nbiDatasetYear string = ''
@description('Set true only for the first manually reviewed FHWA schema or an explicitly approved schema change.')
param nbiApproveSchema bool = false

var resourcePrefix = '${appName}-${environmentName}'
var tags = { product: 'Civil Site Intelligence', environment: environmentName }
var betaDeveloperAccessActive = enableBetaDeveloperAccess && environmentName == 'beta' && billingMode == 'beta_grants'
var nbiImportConfigured = !empty(nbiDatasetYear) && (!empty(nbiImportBlobUri) || (!empty(nbiSourceZipUrl) && !empty(nbiStagingBlobUri)))
var nbiImportArgs = !empty(nbiImportBlobUri)
  ? ['--blob-uri', nbiImportBlobUri, '--year', nbiDatasetYear]
  : ['--source-zip-url', nbiSourceZipUrl, '--stage-blob-uri', nbiStagingBlobUri, '--year', nbiDatasetYear]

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

resource azureMaps 'Microsoft.Maps/accounts@2023-06-01' existing = {
  name: azureMapsAccountName
}

var azureMapsClientId = azureMaps.properties.uniqueId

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
  properties: {
    allowBlobPublicAccess: false
    minimumTlsVersion: 'TLS1_2'
    supportsHttpsTrafficOnly: true
    publicNetworkAccess: 'Disabled'
    networkAcls: {
      bypass: 'AzureServices'
      defaultAction: 'Deny'
      ipRules: []
      virtualNetworkRules: []
    }
  }
}

resource blobService 'Microsoft.Storage/storageAccounts/blobServices@2023-05-01' = {
  parent: storage
  name: 'default'
  properties: {
    isVersioningEnabled: true
    deleteRetentionPolicy: { enabled: true, days: 14 }
    containerDeleteRetentionPolicy: { enabled: true, days: 14 }
  }
}

resource reports 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-05-01' = {
  parent: blobService
  name: 'reports'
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

resource virtualNetwork 'Microsoft.Network/virtualNetworks@2024-05-01' = {
  name: '${resourcePrefix}-vnet'
  location: workloadLocation
  tags: tags
  properties: { addressSpace: { addressPrefixes: ['10.20.0.0/16'] } }
}

resource containerAppsSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  parent: virtualNetwork
  name: 'container-apps'
  properties: {
    addressPrefix: '10.20.0.0/23'
    delegations: [{ name: 'container-apps', properties: { serviceName: 'Microsoft.App/environments' } }]
  }
}

resource postgresSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  parent: virtualNetwork
  name: 'postgres'
  dependsOn: [containerAppsSubnet]
  properties: {
    addressPrefix: '10.20.2.0/28'
    delegations: [{ name: 'postgres-flexible-server', properties: { serviceName: 'Microsoft.DBforPostgreSQL/flexibleServers' } }]
  }
}

resource privateEndpointsSubnet 'Microsoft.Network/virtualNetworks/subnets@2024-05-01' = {
  parent: virtualNetwork
  name: 'private-endpoints'
  dependsOn: [postgresSubnet]
  properties: {
    addressPrefix: '10.20.3.0/27'
    privateEndpointNetworkPolicies: 'Disabled'
  }
}

resource postgresPrivateDns 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: 'private.postgres.database.azure.com'
  location: 'global'
  tags: tags
}

resource postgresPrivateDnsLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
  parent: postgresPrivateDns
  name: '${resourcePrefix}-vnet-link'
  location: 'global'
  properties: { registrationEnabled: false, virtualNetwork: { id: virtualNetwork.id } }
}

resource storageBlobPrivateDns 'Microsoft.Network/privateDnsZones@2024-06-01' = {
  name: 'privatelink.blob.${environment().suffixes.storage}'
  location: 'global'
  tags: tags
}

resource storageBlobPrivateDnsLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2024-06-01' = {
  parent: storageBlobPrivateDns
  name: '${resourcePrefix}-vnet-link'
  location: 'global'
  properties: { registrationEnabled: false, virtualNetwork: { id: virtualNetwork.id } }
}

resource storageBlobPrivateEndpoint 'Microsoft.Network/privateEndpoints@2024-05-01' = {
  name: '${resourcePrefix}-blob-pe'
  location: workloadLocation
  tags: tags
  properties: {
    subnet: { id: privateEndpointsSubnet.id }
    privateLinkServiceConnections: [{
      name: '${resourcePrefix}-blob-connection'
      properties: {
        privateLinkServiceId: storage.id
        groupIds: ['blob']
        requestMessage: 'Civil Site Intelligence private artifact access'
      }
    }]
  }
}

resource storageBlobPrivateDnsZoneGroup 'Microsoft.Network/privateEndpoints/privateDnsZoneGroups@2024-05-01' = {
  parent: storageBlobPrivateEndpoint
  name: 'default'
  properties: {
    privateDnsZoneConfigs: [{
      name: 'blob'
      properties: { privateDnsZoneId: storageBlobPrivateDns.id }
    }]
  }
  dependsOn: [storageBlobPrivateDnsLink]
}

resource stripeKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (billingMode == 'stripe') {
  parent: keyVault
  name: 'stripe-secret-key'
  properties: { value: stripeSecretKey }
}

resource stripeWebhookKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (billingMode == 'stripe') {
  parent: keyVault
  name: 'stripe-webhook-secret'
  properties: { value: stripeWebhookSecret }
}

resource airNowKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (billingMode != 'disabled') {
  parent: keyVault
  name: 'airnow-api-key'
  properties: { value: airNowApiKey }
}

resource nrelKeySecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (billingMode != 'disabled') {
  parent: keyVault
  name: 'nrel-api-key'
  properties: { value: nrelApiKey }
}

resource betaDeveloperEmailSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (betaDeveloperAccessActive) {
  parent: keyVault
  name: 'beta-developer-email'
  properties: { value: betaDeveloperEmail }
}

resource betaDeveloperObjectIdSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = if (betaDeveloperAccessActive) {
  parent: keyVault
  name: 'beta-developer-object-id'
  properties: { value: betaDeveloperObjectId }
}

resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2024-08-01' = {
  name: '${resourcePrefix}-pg'
  location: workloadLocation
  tags: tags
  sku: { name: 'Standard_B1ms', tier: 'Burstable' }
  properties: {
    version: '17'
    administratorLogin: postgresAdminLogin
    administratorLoginPassword: postgresAdminPassword
    storage: { storageSizeGB: 32 }
    backup: { backupRetentionDays: 14, geoRedundantBackup: 'Disabled' }
    highAvailability: { mode: 'Disabled' }
    network: {
      delegatedSubnetResourceId: postgresSubnet.id
      privateDnsZoneArmResourceId: postgresPrivateDns.id
      publicNetworkAccess: 'Disabled'
    }
  }
  dependsOn: [postgresPrivateDnsLink]
}

resource database 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2024-08-01' = {
  parent: postgres
  name: 'civilsite'
  properties: { charset: 'UTF8', collation: 'en_US.utf8' }
}

var postgresConnectionString = 'Host=${postgres.properties.fullyQualifiedDomainName};Port=5432;Database=${database.name};Username=${postgresAdminLogin};Password=${postgresAdminPassword};SSL Mode=Require;Trust Server Certificate=false'

resource postgresConnectionSecret 'Microsoft.KeyVault/vaults/secrets@2023-07-01' = {
  parent: keyVault
  name: 'postgres-connection'
  properties: { value: postgresConnectionString }
}

resource pgExtensions 'Microsoft.DBforPostgreSQL/flexibleServers/configurations@2024-08-01' = {
  parent: postgres
  name: 'azure.extensions'
  properties: { value: 'POSTGIS', source: 'user-override' }
}

resource containerEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: '${resourcePrefix}-cae'
  location: workloadLocation
  tags: tags
  properties: {
    vnetConfiguration: { infrastructureSubnetId: containerAppsSubnet.id, internal: false }
    appLogsConfiguration: { destination: 'log-analytics', logAnalyticsConfiguration: { customerId: logs.properties.customerId, sharedKey: logs.listKeys().primarySharedKey } }
  }
}

resource apiManagedCertificate 'Microsoft.App/managedEnvironments/managedCertificates@2024-03-01' = if (!empty(customApiDomain)) {
  parent: containerEnvironment
  name: '${resourcePrefix}-api-certificate'
  location: workloadLocation
  properties: { subjectName: customApiDomain, domainControlValidation: 'CNAME' }
}

resource pdfRenderer 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-pdf'
  location: workloadLocation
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
        probes: [
          { type: 'Startup', httpGet: { path: '/health', port: 3000, scheme: 'HTTP' }, initialDelaySeconds: 2, periodSeconds: 5, failureThreshold: 20 }
          { type: 'Liveness', httpGet: { path: '/health', port: 3000, scheme: 'HTTP' }, periodSeconds: 20, failureThreshold: 3 }
          { type: 'Readiness', httpGet: { path: '/health', port: 3000, scheme: 'HTTP' }, periodSeconds: 10, failureThreshold: 3 }
        ]
      }]
      scale: { minReplicas: 0, maxReplicas: 2 }
    }
  }
  dependsOn: empty(containerRegistryName) ? [] : [pdfAcrPull]
}

resource api 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-api'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${apiIdentity.id}': {} } }
  properties: {
    managedEnvironmentId: containerEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
        customDomains: empty(customApiDomain) ? [] : [{ name: customApiDomain, bindingType: 'SniEnabled', certificateId: apiManagedCertificate!.id }]
      }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: apiIdentity.id }]
      secrets: concat(
        [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: apiIdentity.id }],
        billingMode == 'stripe' ? [
          { name: 'stripe-secret-key', keyVaultUrl: stripeKeySecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
          { name: 'stripe-webhook-secret', keyVaultUrl: stripeWebhookKeySecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
        ] : [],
        billingMode != 'disabled' ? [
          { name: 'airnow-api-key', keyVaultUrl: airNowKeySecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
          { name: 'nrel-api-key', keyVaultUrl: nrelKeySecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
        ] : [],
        betaDeveloperAccessActive ? [
          { name: 'beta-developer-email', keyVaultUrl: betaDeveloperEmailSecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
          { name: 'beta-developer-object-id', keyVaultUrl: betaDeveloperObjectIdSecret!.properties.secretUriWithVersion, identity: apiIdentity.id }
        ] : [])
    }
    template: {
      containers: [{
        name: 'api'
        image: apiImage
        env: concat(
          [
            { name: 'ASPNETCORE_URLS', value: 'http://+:8080' }
            { name: 'AZURE_CLIENT_ID', value: apiIdentity.properties.clientId }
            { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }
            { name: 'Authentication__Authority', value: entraApiAuthority }
            { name: 'Authentication__Audience', value: entraAudience }
            { name: 'App__PublicUrl', value: effectivePublicWebOrigin }
            { name: 'App__ReleaseChannel', value: environmentName }
            { name: 'Billing__Mode', value: billingMode }
            { name: 'AzureMaps__ClientId', value: azureMapsClientId }
            { name: 'Storage__ServiceUri', value: storage.properties.primaryEndpoints.blob }
            { name: 'Storage__Container', value: 'reports' }
            { name: 'ServiceBus__FullyQualifiedNamespace', value: '${serviceBus.name}.servicebus.windows.net' }
            { name: 'ServiceBus__QueueName', value: reportQueue.name }
            { name: 'PdfRenderer__BaseUrl', value: 'https://${pdfRenderer.properties.configuration.ingress.fqdn}' }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
            { name: 'OTEL_SERVICE_NAME', value: 'civil-site-api' }
            { name: 'Worker__RunInApi', value: 'false' }
            { name: 'Proxy__KnownNetwork', value: containerAppsSubnet.properties.addressPrefix }
            { name: 'Providers__NwsUserAgent', value: nwsUserAgent }
          ],
          billingMode == 'stripe' ? [
            { name: 'Stripe__SecretKey', secretRef: 'stripe-secret-key' }
            { name: 'Stripe__WebhookSecret', secretRef: 'stripe-webhook-secret' }
            { name: 'Stripe__ProPriceId', value: stripeProPriceId }
          ] : [],
          billingMode != 'disabled' ? [
            { name: 'Providers__AirNowApiKey', secretRef: 'airnow-api-key' }
            { name: 'Providers__NrelApiKey', secretRef: 'nrel-api-key' }
          ] : [],
          betaDeveloperAccessActive ? [
            { name: 'BetaDeveloperAccess__Enabled', value: 'true' }
            { name: 'BetaDeveloperAccess__Unlimited', value: string(enableBetaDeveloperUnlimitedAccess) }
            { name: 'BetaDeveloperAccess__Email', secretRef: 'beta-developer-email' }
            { name: 'BetaDeveloperAccess__ObjectId', secretRef: 'beta-developer-object-id' }
          ] : [])
        resources: { cpu: json('0.5'), memory: '1Gi' }
        probes: [
          { type: 'Startup', httpGet: { path: '/health/live', port: 8080, scheme: 'HTTP' }, initialDelaySeconds: 3, periodSeconds: 5, failureThreshold: 20 }
          { type: 'Liveness', httpGet: { path: '/health/live', port: 8080, scheme: 'HTTP' }, periodSeconds: 20, failureThreshold: 3 }
          { type: 'Readiness', httpGet: { path: '/health/ready', port: 8080, scheme: 'HTTP' }, periodSeconds: 10, failureThreshold: 3 }
        ]
      }]
      scale: { minReplicas: 1, maxReplicas: 3 }
    }
  }
  dependsOn: [apiKeyVaultAccess, apiAcrPull, apiMapsAccess]
}

resource worker 'Microsoft.App/containerApps@2024-03-01' = {
  name: '${resourcePrefix}-worker'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    managedEnvironmentId: containerEnvironment.id
    configuration: {
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: concat(
        [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: workerIdentity.id }],
        billingMode != 'disabled' ? [
          { name: 'airnow-api-key', keyVaultUrl: airNowKeySecret!.properties.secretUriWithVersion, identity: workerIdentity.id }
          { name: 'nrel-api-key', keyVaultUrl: nrelKeySecret!.properties.secretUriWithVersion, identity: workerIdentity.id }
        ] : [],
        betaDeveloperAccessActive ? [
          { name: 'beta-developer-email', keyVaultUrl: betaDeveloperEmailSecret!.properties.secretUriWithVersion, identity: workerIdentity.id }
          { name: 'beta-developer-object-id', keyVaultUrl: betaDeveloperObjectIdSecret!.properties.secretUriWithVersion, identity: workerIdentity.id }
        ] : [])
    }
    template: {
      containers: [{
        name: 'worker'
        image: workerImage
        env: concat([
          { name: 'AZURE_CLIENT_ID', value: workerIdentity.properties.clientId }
          { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }
          { name: 'App__ReleaseChannel', value: environmentName }
          { name: 'Billing__Mode', value: billingMode }
          { name: 'Storage__ServiceUri', value: storage.properties.primaryEndpoints.blob }
          { name: 'Storage__Container', value: 'reports' }
          { name: 'ServiceBus__FullyQualifiedNamespace', value: '${serviceBus.name}.servicebus.windows.net' }
          { name: 'ServiceBus__QueueName', value: reportQueue.name }
          { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: insights.properties.ConnectionString }
          { name: 'OTEL_SERVICE_NAME', value: 'civil-site-worker' }
          { name: 'SourceMonitoring__Enabled', value: 'true' }
          { name: 'SourceMonitoring__IntervalHours', value: '168' }
          { name: 'Providers__NwsUserAgent', value: nwsUserAgent }
        ], billingMode != 'disabled' ? [
          { name: 'Providers__AirNowApiKey', secretRef: 'airnow-api-key' }
          { name: 'Providers__NrelApiKey', secretRef: 'nrel-api-key' }
        ] : [], betaDeveloperAccessActive ? [
          { name: 'BetaDeveloperAccess__Enabled', value: 'true' }
          { name: 'BetaDeveloperAccess__Unlimited', value: string(enableBetaDeveloperUnlimitedAccess) }
          { name: 'BetaDeveloperAccess__Email', secretRef: 'beta-developer-email' }
          { name: 'BetaDeveloperAccess__ObjectId', secretRef: 'beta-developer-object-id' }
        ] : [])
        resources: { cpu: json('0.5'), memory: '1Gi' }
      }]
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
var azureMapsDataReaderRole = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '423170ca-a8f6-4b0f-8487-9e4eb8f49bfa')

resource apiBlobAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, apiIdentity.id, blobDataContributorRole)
  scope: storage
  properties: { roleDefinitionId: blobDataContributorRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
}

resource workerBlobAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(storage.id, workerIdentity.id, blobDataContributorRole)
  scope: storage
  properties: { roleDefinitionId: blobDataContributorRole, principalId: workerIdentity.properties.principalId, principalType: 'ServicePrincipal' }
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

resource apiMapsAccess 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(azureMaps.id, apiIdentity.id, azureMapsDataReaderRole)
  scope: azureMaps
  properties: { roleDefinitionId: azureMapsDataReaderRole, principalId: apiIdentity.properties.principalId, principalType: 'ServicePrincipal' }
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
  sku: { name: staticWebAppSku, tier: staticWebAppSku }
  properties: { allowConfigFileUpdates: true, enterpriseGradeCdnStatus: 'Disabled', stagingEnvironmentPolicy: 'Enabled' }
}

var effectivePublicWebOrigin = empty(publicWebOrigin) ? 'https://${web.properties.defaultHostname}' : publicWebOrigin

resource webCustomDomain 'Microsoft.Web/staticSites/customDomains@2023-12-01' = if (!empty(customWebDomain)) {
  parent: web
  name: customWebDomain
  properties: { validationMethod: 'dns-txt-token' }
}

resource fdotImport 'Microsoft.App/jobs@2024-03-01' = {
  name: '${resourcePrefix}-fdot-import'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    environmentId: containerEnvironment.id
    configuration: {
      triggerType: 'Schedule'
      replicaTimeout: 3600
      replicaRetryLimit: 2
      scheduleTriggerConfig: { cronExpression: '0 4 * * 1', parallelism: 1, replicaCompletionCount: 1 }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: workerIdentity.id }]
    }
    template: {
      containers: [{
        name: 'fdot-import'
        image: fdotIngestImage
        env: [{ name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }]
        resources: { cpu: json('0.5'), memory: '1Gi' }
      }]
    }
  }
  dependsOn: empty(containerRegistryName) ? [] : [workerAcrPull]
}

resource migrationJob 'Microsoft.App/jobs@2024-03-01' = {
  name: '${resourcePrefix}-db-migrate'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    environmentId: containerEnvironment.id
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 1800
      replicaRetryLimit: 1
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: workerIdentity.id }]
    }
    template: {
      containers: [{
        name: 'db-migrate'
        image: migrationImage
        env: [{ name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }]
        resources: { cpu: json('0.5'), memory: '1Gi' }
      }]
    }
  }
  dependsOn: [workerKeyVaultAccess, workerAcrPull]
}

resource releaseOps 'Microsoft.App/jobs@2024-03-01' = if (billingMode == 'beta_grants') {
  name: '${resourcePrefix}-release-ops'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    environmentId: containerEnvironment.id
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 600
      replicaRetryLimit: 0
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: workerIdentity.id }]
    }
    template: {
      containers: [{
        name: 'release-ops'
        image: releaseOpsImage
        env: [
          { name: 'AZURE_CLIENT_ID', value: workerIdentity.properties.clientId }
          { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }
          { name: 'App__ReleaseChannel', value: environmentName }
          { name: 'Billing__Mode', value: billingMode }
          { name: 'Storage__ServiceUri', value: storage.properties.primaryEndpoints.blob }
          { name: 'Storage__Container', value: 'reports' }
        ]
        resources: { cpu: json('0.25'), memory: '0.5Gi' }
      }]
    }
  }
  dependsOn: [workerKeyVaultAccess, workerBlobAccess, workerAcrPull]
}

resource nbiImport 'Microsoft.App/jobs@2024-03-01' = if (nbiImportConfigured) {
  name: '${resourcePrefix}-nbi-import'
  location: workloadLocation
  tags: tags
  identity: { type: 'UserAssigned', userAssignedIdentities: { '${workerIdentity.id}': {} } }
  properties: {
    environmentId: containerEnvironment.id
    configuration: {
      triggerType: 'Manual'
      replicaTimeout: 7200
      replicaRetryLimit: 1
      manualTriggerConfig: { parallelism: 1, replicaCompletionCount: 1 }
      registries: empty(containerRegistryName) ? [] : [{ server: containerRegistry!.properties.loginServer, identity: workerIdentity.id }]
      secrets: [{ name: 'postgres-connection', keyVaultUrl: postgresConnectionSecret.properties.secretUriWithVersion, identity: workerIdentity.id }]
    }
    template: {
      containers: [{
        name: 'nbi-import'
        image: nbiIngestImage
        args: concat(nbiImportArgs, nbiApproveSchema ? ['--approve-schema'] : [])
        env: [
          { name: 'AZURE_CLIENT_ID', value: workerIdentity.properties.clientId }
          { name: 'ConnectionStrings__Postgres', secretRef: 'postgres-connection' }
        ]
        resources: { cpu: json('1.0'), memory: '2Gi' }
      }]
    }
  }
  dependsOn: [workerKeyVaultAccess, workerBlobAccess, workerAcrPull]
}

resource alertActionGroup 'Microsoft.Insights/actionGroups@2023-01-01' = {
  name: '${resourcePrefix}-alerts'
  location: 'global'
  tags: tags
  properties: {
    groupShortName: 'csi-alerts'
    enabled: true
    emailReceivers: [{ name: 'publisher', emailAddress: alertEmail, useCommonAlertSchema: true }]
  }
}

resource applicationFailureAlert 'Microsoft.Insights/scheduledQueryRules@2023-12-01' = if (enableApplicationLogAlerts) {
  name: '${resourcePrefix}-application-failures'
  location: location
  tags: tags
  properties: {
    displayName: 'Civil Site Intelligence application failures'
    enabled: true
    severity: 1
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    skipQueryValidation: true
    scopes: [insights.id]
    criteria: { allOf: [{ query: 'AppExceptions | where TimeGenerated > ago(5m)', timeAggregation: 'Count', operator: 'GreaterThan', threshold: 0, failingPeriods: { numberOfEvaluationPeriods: 1, minFailingPeriodsToAlert: 1 } }] }
    actions: { actionGroups: [alertActionGroup.id] }
  }
}

resource sourceSchemaAlert 'Microsoft.Insights/scheduledQueryRules@2023-12-01' = if (enableApplicationLogAlerts) {
  name: '${resourcePrefix}-source-schema'
  location: location
  tags: tags
  properties: {
    displayName: 'Civil Site Intelligence source schema or contract failure'
    enabled: true
    severity: 2
    evaluationFrequency: 'PT15M'
    windowSize: 'PT15M'
    skipQueryValidation: true
    scopes: [insights.id]
    criteria: { allOf: [{ query: 'AppTraces | where TimeGenerated > ago(15m) | where Message has_any ("schema changed", "contract check failed", "circuit", "rate limit")', timeAggregation: 'Count', operator: 'GreaterThan', threshold: 0, failingPeriods: { numberOfEvaluationPeriods: 1, minFailingPeriodsToAlert: 1 } }] }
    actions: { actionGroups: [alertActionGroup.id] }
  }
}

resource workflowAlert 'Microsoft.Insights/scheduledQueryRules@2023-12-01' = if (enableApplicationLogAlerts) {
  name: '${resourcePrefix}-workflow-failures'
  location: location
  tags: tags
  properties: {
    displayName: 'Civil Site Intelligence queue, PDF, billing, or authentication failure'
    enabled: true
    severity: 1
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    skipQueryValidation: true
    scopes: [insights.id]
    criteria: { allOf: [{ query: 'AppTraces | where TimeGenerated > ago(15m) | where Message has_any ("webhook", "PDF", "report job", "authentication", "outside the United States") | where SeverityLevel >= 3', timeAggregation: 'Count', operator: 'GreaterThan', threshold: 0, failingPeriods: { numberOfEvaluationPeriods: 1, minFailingPeriodsToAlert: 1 } }] }
    actions: { actionGroups: [alertActionGroup.id] }
  }
}

resource queueBacklogAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${resourcePrefix}-queue-backlog'
  location: 'global'
  tags: tags
  properties: {
    description: 'Report queue has more than 100 active messages for 15 minutes.'
    severity: 1
    enabled: true
    scopes: [serviceBus.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT15M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [{
        name: 'ReportQueueBacklog'
        criterionType: 'StaticThresholdCriterion'
        metricNamespace: 'Microsoft.ServiceBus/namespaces'
        metricName: 'ActiveMessages'
        operator: 'GreaterThan'
        threshold: 100
        timeAggregation: 'Average'
        dimensions: [{ name: 'EntityName', operator: 'Include', values: [reportQueue.name] }]
        skipMetricValidation: false
      }]
    }
    actions: [{ actionGroupId: alertActionGroup.id }]
  }
}

resource queueDeadLetterAlert 'Microsoft.Insights/metricAlerts@2018-03-01' = {
  name: '${resourcePrefix}-queue-dead-letter'
  location: 'global'
  tags: tags
  properties: {
    description: 'A report job entered the dead-letter queue.'
    severity: 1
    enabled: true
    scopes: [serviceBus.id]
    evaluationFrequency: 'PT5M'
    windowSize: 'PT5M'
    criteria: {
      'odata.type': 'Microsoft.Azure.Monitor.SingleResourceMultipleMetricCriteria'
      allOf: [{
        name: 'ReportQueueDeadLetters'
        criterionType: 'StaticThresholdCriterion'
        metricNamespace: 'Microsoft.ServiceBus/namespaces'
        metricName: 'DeadletteredMessages'
        operator: 'GreaterThan'
        threshold: 0
        timeAggregation: 'Maximum'
        dimensions: [{ name: 'EntityName', operator: 'Include', values: [reportQueue.name] }]
        skipMetricValidation: false
      }]
    }
    actions: [{ actionGroupId: alertActionGroup.id }]
  }
}

resource operationsWorkbook 'Microsoft.Insights/workbooks@2022-04-01' = {
  name: guid(resourceGroup().id, resourcePrefix, 'operations-workbook')
  location: location
  kind: 'shared'
  tags: tags
  properties: {
    displayName: 'Civil Site Intelligence operations'
    category: 'workbook'
    sourceId: insights.id
    version: '1.0'
    serializedData: string({
      version: 'Notebook/1.0'
      items: [
        { type: 1, content: { json: '# Civil Site Intelligence operations\nReport latency/outcomes, provider degradation, PDF outcomes, billing/authentication failures, source-contract changes, and rejected international requests.' }, name: 'overview' }
        { type: 3, content: { version: 'KqlItem/1.0', title: 'Report duration p95 and outcomes', query: 'AppMetrics | where Name startswith "report." | summarize Value=sum(Sum) by Name, bin(TimeGenerated, 5m) | order by TimeGenerated asc', size: 0, timeContext: { durationMs: 86400000 }, queryType: 0, resourceType: 'microsoft.insights/components' }, name: 'reports' }
        { type: 3, content: { version: 'KqlItem/1.0', title: 'Provider and PDF outcomes', query: 'AppMetrics | where Name in ("provider.outcomes", "pdf.outcomes") | summarize Value=sum(Sum) by Name, tostring(Properties), bin(TimeGenerated, 5m)', size: 0, timeContext: { durationMs: 86400000 }, queryType: 0, resourceType: 'microsoft.insights/components' }, name: 'providers-pdf' }
        { type: 3, content: { version: 'KqlItem/1.0', title: 'Release-gate failures', query: 'AppTraces | where Message has_any ("schema changed", "contract check failed", "webhook", "authentication", "outside the United States", "PDF", "report job") | project TimeGenerated, SeverityLevel, Message | order by TimeGenerated desc', size: 0, timeContext: { durationMs: 604800000 }, queryType: 0, resourceType: 'microsoft.insights/components' }, name: 'release-failures' }
      ]
      fallbackResourceIds: [insights.id]
    })
  }
}

output apiUrl string = 'https://${api.properties.configuration.ingress.fqdn}'
output webHost string = web.properties.defaultHostname
output azureMapsClientId string = azureMapsClientId
output keyVaultName string = keyVault.name
output serviceBusQueue string = reportQueue.name
output pdfRendererHost string = pdfRenderer.properties.configuration.ingress.fqdn
output operationsWorkbookName string = operationsWorkbook.properties.displayName
output migrationJobName string = migrationJob.name
output nbiImportJobName string = !nbiImportConfigured ? '' : nbiImport!.name
output releaseOpsJobName string = billingMode == 'beta_grants' ? releaseOps!.name : ''
