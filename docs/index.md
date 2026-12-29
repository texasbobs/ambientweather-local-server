---
layout: default
title: Home
nav_order: 0
---

# Home

A self-hosted server for receiving metrics directly from the AmbientWeather Console on your local network and exposing this data as Prometheus metrics.

* Stays local on your network
* Optionally exposes AmbientWeather Console data as Prometheus metrics
* Provides an optional [REST API v1]({{ site.baseurl }}{% link REST_API.md %}) for current conditions and sensor health
* Offers [ASCOM Alpaca ObservingConditions]({{ site.baseurl }}{% link ALPACA.md %}) for weather clients such as NINA
* Optionally enriches additional data from [AmbientWeather Network cloud]({{ site.baseurl }}{% link metrics.md %})

Head on over to the [Install]({{ site.baseurl }}{% link install/index.md %}) page to get started!

![Grafana Dashboard Demo](https://github.com/philosowaffle/ambientweather-local-server/raw/main/images/grafana_dashbaord.gif?raw=true "Grafana Dashboard Demo")

## Supported Platforms

* Windows
* Mac
* Linux
* Docker

## Contributors

Special thanks to all the [contributors](https://github.com/philosowaffle/ambientweather-local-server/graphs/contributors) who have helped improve this project!
