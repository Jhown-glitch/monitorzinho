// Configuração do projeto Android do Bastidor.
// Um único módulo (:app) por enquanto — simples de compilar e de entender.
pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        mavenCentral()
    }
}
rootProject.name = "Bastidor"
include(":app")
