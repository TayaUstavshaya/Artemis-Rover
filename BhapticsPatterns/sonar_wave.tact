{
  "intervalMillis": 20,
  "size": 20,
  "durationMillis": 650,
  "project": {
    "name": "sonar_wave",
    "description": "Expanding radial sonar wave from center chest to corners plus back echo",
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
                          "intensity": 0.9,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.55,
                          "time": 500,
                          "x": 0.14,
                          "y": 0.14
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
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.55,
                          "time": 500,
                          "x": 0.86,
                          "y": 0.14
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
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.55,
                          "time": 500,
                          "x": 0.14,
                          "y": 0.86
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
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.55,
                          "time": 500,
                          "x": 0.86,
                          "y": 0.86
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
                  "feedback": []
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
            "offsetTime": 400,
            "modes": {
              "VestFront": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 400,
                      "playbackType": "NONE",
                      "pointList": []
                    }
                  ]
                },
                "pathMode": {
                  "feedback": []
                },
                "mode": "PATH_MODE"
              },
              "VestBack": {
                "dotMode": {
                  "dotConnected": false,
                  "feedback": [
                    {
                      "startTime": 0,
                      "endTime": 400,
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
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.35,
                          "time": 400,
                          "x": 0.16,
                          "y": 0.16
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.35,
                          "time": 400,
                          "x": 0.84,
                          "y": 0.16
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.35,
                          "time": 400,
                          "x": 0.16,
                          "y": 0.84
                        }
                      ]
                    },
                    {
                      "movingPattern": "CONST_SPEED",
                      "playbackType": "FADE_OUT",
                      "visible": true,
                      "pointList": [
                        {
                          "intensity": 0.65,
                          "time": 0,
                          "x": 0.5,
                          "y": 0.5
                        },
                        {
                          "intensity": 0.35,
                          "time": 400,
                          "x": 0.84,
                          "y": 0.84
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