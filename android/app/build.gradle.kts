// Módulo principal do aplicativo Bastidor.
plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "com.matteisstudio.bastidor"
    // SDK 35 (Android 15): estável e com suporte completo no AGP 8.7.
    compileSdk = 35

    defaultConfig {
        applicationId = "com.matteisstudio.bastidor"
        // Menor versão viável com Jetpack Compose: Android 5.0 (API 21).
        // Decisão provisória do Davi; pode subir antes do lançamento.
        minSdk = 21
        targetSdk = 35
        versionCode = 1
        versionName = "0.1.0"
    }

    buildTypes {
        release {
            // Sem ofuscação por enquanto: facilita depurar o MVP.
            // Assinatura de release entra quando houver chave própria.
            isMinifyEnabled = false
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
    buildFeatures {
        compose = true
    }
    packaging {
        resources {
            excludes += "/META-INF/{AL2.0,LGPL2.1}"
        }
    }
}

dependencies {
    // Base AndroidX
    implementation("androidx.core:core-ktx:1.15.0")
    implementation("androidx.activity:activity-compose:1.9.3")

    // Jetpack Compose (BOM fixa versões compatíveis entre si)
    val composeBom = platform("androidx.compose:compose-bom:2024.12.01")
    implementation(composeBom)
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.ui:ui-graphics")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
    implementation("androidx.compose.ui:ui-tooling-preview")
    debugImplementation("androidx.compose.ui:ui-tooling")

    // WebSocket com o agente do PC (tempo real, protocolo do Bastidor)
    implementation("com.squareup.okhttp3:okhttp:4.12.0")

    // JSON usa o org.json que já vem no Android: nenhuma dependência extra.
}
