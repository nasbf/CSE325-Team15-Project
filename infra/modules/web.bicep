param environmentName string
param location string
param tags object
param appServiceSku string
param seedDemoData bool

var suffix = uniqueString(subscription().id, environmentName)

resource plan 'Microsoft.Web/serverfarms@2024-04-01' = {
  name: 'plan-recipefy-${suffix}'
  location: location
  tags: tags
  kind: 'linux'
  sku: { name: appServiceSku }
  properties: { reserved: true } // reserved = Linux
}

resource site 'Microsoft.Web/sites@2024-04-01' = {
  name: 'app-recipefy-${suffix}'
  location: location
  // azd finds the deploy target by this tag.
  tags: union(tags, { 'azd-service-name': 'web' })
  kind: 'app,linux'
  properties: {
    serverFarmId: plan.id
    httpsOnly: true
    siteConfig: {
      linuxFxVersion: 'DOTNETCORE|10.0'
      alwaysOn: appServiceSku != 'F1' // the Free tier does not support Always On
      webSocketsEnabled: true // Blazor Server talks over SignalR
      http20Enabled: true
      ftpsState: 'Disabled'
      minTlsVersion: '1.2'
      appSettings: [
        // /home is the persistent share on Linux App Service; it survives restarts and redeploys.
        { name: 'ConnectionStrings__DefaultConnection', value: 'Data Source=/home/recipefy.db' }
        { name: 'Database__MigrateOnStartup', value: 'true' }
        { name: 'Database__Seed', value: string(seedDemoData) }
        // Behind the App Service front end, so HTTPS redirection must trust X-Forwarded-Proto.
        { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
      ]
    }
  }
}

output name string = site.name
output url string = 'https://${site.properties.defaultHostName}'
