// Recipefy demo environment: one resource group holding a Linux App Service that runs the Blazor app.
// The SQLite database lives on the App Service /home share, so keep the plan at a single instance.
targetScope = 'subscription'

@minLength(1)
@maxLength(32)
@description('Environment name (azd env name). Used in resource names and tags.')
param environmentName string

@description('Azure region for every resource.')
param location string

@description('App Service plan SKU. F1 is free but has no Always On (the app sleeps when idle and SignalR circuits drop); use B1 or higher for Always On.')
param appServiceSku string = 'F1'

@description('Fill an empty database with the demo cooks and recipes (shared, publicly known password).')
param seedDemoData bool = false

var tags = { 'azd-env-name': environmentName, app: 'recipefy' }

resource rg 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-recipefy-${environmentName}'
  location: location
  tags: tags
}

module web 'modules/web.bicep' = {
  name: 'web'
  scope: rg
  params: {
    environmentName: environmentName
    location: location
    tags: tags
    appServiceSku: appServiceSku
    seedDemoData: seedDemoData
  }
}

output AZURE_LOCATION string = location
output AZURE_RESOURCE_GROUP string = rg.name
output WEB_APP_NAME string = web.outputs.name
output WEB_APP_URL string = web.outputs.url
