{
  "intervalMillis": 20,
  "size": 20,
  "durationMillis": 750,
  "project": {
    "name": "geyser_eruption",
    "description": "Intense two-wave upward cryo-geyser blast across VestFront and VestBack",
    "mediaFileDuration": 0,
    "layout": {
      "name": "Tactot",
      "type": "Tactot",
      "layouts": {
        "VestFront": [
          {
            "index": 0,
            "x": 0.22,
            "y": 0.16
          },
          {
            "index": 1,
            "x": 0.4,
            "y": 0.16
          },
          {
            "index": 2,
            "x": 0.6,
            "y": 0.16
          },
          {
            "index": 3,
            "x": 0.78,
            "y": 0.16
          },
          {
            "index": 4,
            "x": 0.22,
            "y": 0.33
          },
          {
            "index": 5,
            "x": 0.4,
            "y": 0.33
          },
          {
            "index": 6,
            "x": 0.6,
            "y": 0.33
          },
          {
            "index": 7,
            "x": 0.78,
            "y": 0.33
          },
          {
            "index": 8,
            "x": 0.22,
            "y": 0.5
          },
          {
            "index": 9,
            "x": 0.4,
            "y": 0.5
          },
          {
            "index": 10,
            "x": 0.6,
            "y": 0.5
          },
          {
            "index": 11,
            "x": 0.78,
            "y": 0.5
          },
          {
            "index": 12,
            "x": 0.22,
            "y": 0.67
          },
          {
            "index": 13,
            "x": 0.4,
            "y": 0.67
          },
          {
            "index": 14,
            "x": 0.6,
            "y": 0.67
          },
          {
            "index": 15,
            "x": 0.78,
            "y": 0.67
          },
          {
            "index": 16,
            "x": 0.22,
            "y": 0.84
          },
          {
            "index": 17,
            "x": 0.4,
            "y": 0.84
          },
          {
            "index": 18,
            "x": 0.6,
            "y": 0.84
          },
          {
            "index": 19,
            "x": 0.78,
            "y": 0.84
          }
        ],
        "VestBack": [
          {
            "index": 0,
            "x": 0.22,
            "y": 0.16
          },
          {
            "index": 1,
            "x": 0.4,
            "y": 0.16
          },
          {
            "index": 2,
            "x": 0.6,
            "y": 0.16
          },
          {
            "index": 3,
            "x": 0.78,
            "y": 0.16
          },
          {
            "index": 4,
            "x": 0.22,
            "y": 0.33
          },
          {
            "index": 5,
            "x": 0.4,
            "y": 0.33
          },
          {
            "index": 6,
            "x": 0.6,
            "y": 0.33
          },
          {
            "index": 7,
            "x": 0.78,
            "y": 0.33
          },
          {
            "index": 8,
            "x": 0.22,
            "y": 0.5
          },
          {
            "index": 9,
            "x": 0.4,
            "y": 0.5
          },
          {
            "index": 10,
            "x": 0.6,
            "y": 0.5
          },
          {
            "index": 11,
            "x": 0.78,
            "y": 0.5
          },
          {
            "index": 12,
            "x": 0.22,
            "y": 0.67
          },
          {
            "index": 13,
            "x": 0.4,
            "y": 0.67
          },
          {
            "index": 14,
            "x": 0.6,
            "y": 0.67
          },
          {
            "index": 15,
            "x": 0.78,
            "y": 0.67
          },
          {
            "index": 16,
            "x": 0.22,
            "y": 0.84
          },
          {
            "index": 17,
            "x": 0.4,
            "y": 0.84
          },
          {
            "index": 18,
            "x": 0.6,
            "y": 0.84
          },
          {
            "index": 19,
            "x": 0.78,
            "y": 0.84
          }
        ]
      }
    },
    "tracks": [
      {
        "enable": true,
        "effects": [
          {
            "name": "",
            "startTime": 0,
            "offsetTime": 450,
            "modes": {
              "VestFront": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 450,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 1.0,
                          "time": 0,
                          "x": 0.26,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.85,
                          "time": 450,
                          "x": 0.26,
                          "y": 0.0
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 1.0,
                          "time": 0,
                          "x": 0.5,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.85,
                          "time": 450,
                          "x": 0.5,
                          "y": 0.0
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 1.0,
                          "time": 0,
                          "x": 0.74,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.85,
                          "time": 450,
                          "x": 0.74,
                          "y": 0.0
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              },
              "VestBack": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 450,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.9,
                          "time": 0,
                          "x": 0.28,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.75,
                          "time": 450,
                          "x": 0.28,
                          "y": 0.0
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.9,
                          "time": 0,
                          "x": 0.72,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.75,
                          "time": 450,
                          "x": 0.72,
                          "y": 0.0
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              }
            }
          }
        ]
      },
      {
        "enable": true,
        "effects": [
          {
            "name": "",
            "startTime": 250,
            "offsetTime": 500,
            "modes": {
              "VestFront": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 500,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.38,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.7,
                          "time": 500,
                          "x": 0.2,
                          "y": 0.0
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.62,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.7,
                          "time": 500,
                          "x": 0.8,
                          "y": 0.0
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              },
              "VestBack": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 500,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": [
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.95,
                          "time": 0,
                          "x": 0.5,
                          "y": 1.0
                        },
                        {
                          "intensity": 0.75,
                          "time": 500,
                          "x": 0.5,
                          "y": 0.0
                        }
                      ]
                    }
                  ]
                },
                "mode": "PATH_MODE"
              }
            }
          }
        ]
      }
    ]
  }
}